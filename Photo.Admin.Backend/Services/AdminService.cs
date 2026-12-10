using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    public class AdminService : IAdminService
    {
        private readonly MongoDbContext _db;
        private readonly IStorageService _storage;
        private readonly IContestSettingsService _settings;
        private readonly IJudgingImageService _judging;
        private readonly ILogger<AdminService> _logger;

        public AdminService(MongoDbContext db, IStorageService storage, IContestSettingsService settings,
            IJudgingImageService judging, ILogger<AdminService> logger)
        {
            _db = db;
            _storage = storage;
            _settings = settings;
            _judging = judging;
            _logger = logger;
        }

        // ───────────────────────── Dashboard ─────────────────────────

        public async Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default)
        {
            var settings = await _settings.GetAsync(ct);
            var dto = new AdminDashboardDto
            {
                TotalParticipants = await _db.Users.CountDocumentsAsync(x => x.Role == UserRoles.User, cancellationToken: ct),
                Settings = _settings.ToDto(settings)
            };

            foreach (var theme in Enum.GetValues<PhotoTheme>())
            {
                var stats = new ThemeStatsDto
                {
                    Theme = theme,
                    Selected = await CountAsync(theme, PhotoStatus.Selected, ct),
                    Rejected = await CountAsync(theme, PhotoStatus.Rejected, ct),
                    Pending = await CountAsync(theme, PhotoStatus.Pending, ct),
                    SelectionLimit = settings.SelectionLimits.TryGetValue(theme.ToString(), out var l) ? l : null
                };
                stats.TotalSubmissions = stats.Selected + stats.Rejected + stats.Pending;
                dto.Themes.Add(stats);
            }

            dto.TotalSubmissions = dto.Themes.Sum(t => t.TotalSubmissions);
            dto.TotalSelected = dto.Themes.Sum(t => t.Selected);
            dto.TotalRejected = dto.Themes.Sum(t => t.Rejected);
            dto.TotalPending = dto.Themes.Sum(t => t.Pending);
            return dto;
        }

        private Task<long> CountAsync(PhotoTheme theme, PhotoStatus status, CancellationToken ct) =>
            _db.Photos.CountDocumentsAsync(x => x.Theme == theme && x.Status == status, cancellationToken: ct);

        // ───────────────────────── Users ─────────────────────────

        public async Task<PagedResult<AdminUserDto>> GetUsersAsync(UserFilterRequest filter, CancellationToken ct = default)
        {
            var f = Builders<User>.Filter;
            var query = f.Empty;

            if (!string.IsNullOrWhiteSpace(filter.Role)) query &= f.Eq(x => x.Role, filter.Role);
            if (filter.IsActive.HasValue) query &= f.Eq(x => x.IsActive, filter.IsActive.Value);
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var rx = new BsonRegularExpression(Regex.Escape(filter.Search.Trim()), "i");
                query &= f.Or(f.Regex(x => x.FullName, rx), f.Regex(x => x.Email, rx), f.Regex(x => x.MobileNumber, rx),
                              f.Regex(x => x.ContestantNumber, rx));
            }

            var (skip, take) = Guard.Paging(filter);
            var total = await _db.Users.CountDocumentsAsync(query, cancellationToken: ct);
            var users = await _db.Users.Find(query).SortByDescending(x => x.CreatedAt).Skip(skip).Limit(take).ToListAsync(ct);

            var counts = await PhotoCountsAsync(users.Select(u => u.Id).ToList(), ct);
            return new PagedResult<AdminUserDto>
            {
                Items = users.Select(u => u.ToAdminUserDto(counts.GetValueOrDefault(u.Id))).ToList(),
                Page = filter.Page,
                PageSize = take,
                TotalCount = total
            };
        }

        public async Task<AdminUserDetailDto> GetUserDetailAsync(string userId, CancellationToken ct = default)
        {
            Guard.ValidId(userId, "User");
            var user = await _db.Users.Find(x => x.Id == userId).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("User", userId);

            // Business decision: Admin always sees an individual contestant's photographs here (to screen and
            // delete unwanted ones), even during blind judging. This links the contestant to their entry codes for
            // Admin only; the Photographs list and the jury view stay blind until identities are revealed.
            var photos = await _db.Photos.Find(x => x.UserId == userId).SortByDescending(x => x.CreatedAt).ToListAsync(ct);
            return new AdminUserDetailDto
            {
                User = user.ToAdminUserDto(photos.Count),
                Photos = photos.Select(p => p.ToAdminPhotoDto(_judging.GetUrl(p), user, revealed: true)).ToList()
            };
        }

        public async Task SetUserActiveAsync(string adminId, string userId, bool isActive, CancellationToken ct = default)
        {
            Guard.ValidId(userId, "User");
            if (userId == adminId && !isActive)
                throw new BadRequestException("You cannot deactivate your own account.");

            var result = await _db.Users.UpdateOneAsync(x => x.Id == userId,
                Builders<User>.Update.Set(x => x.IsActive, isActive).Set(x => x.UpdatedAt, DateTime.UtcNow),
                cancellationToken: ct);
            if (result.MatchedCount == 0) throw new NotFoundException("User", userId);

            _logger.LogInformation("Admin {AdminId} set user {UserId} active={IsActive}", adminId, userId, isActive);
        }

        // ───────────────────────── Photos: removal ─────────────────────────

        /// <summary>
        /// Admin screening: permanently removes one unwanted / inappropriate photograph. Only that photograph
        /// is affected; the contestant's account and other photographs stay as they are.
        /// Same order as the participant delete workflow: database first (photo record, then any jury scores
        /// for it), then the image files (original and judging copy; a failed file delete is logged, not fatal).
        /// Once the record is gone the photo no longer appears to the contestant, the admin lists or the jury.
        /// Refused after results are published, so the published results stay consistent.
        /// </summary>
        public async Task<DeletePhotoResultDto> DeletePhotoAsync(string adminId, string photoId, CancellationToken ct = default)
        {
            Guard.ValidId(photoId, "Photo");
            var photo = await _db.Photos.Find(x => x.Id == photoId).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("Photo", photoId);

            var settings = await _settings.GetAsync(ct);
            if (settings.ResultsPublished)
                throw new ConflictException("Photographs cannot be deleted after the results have been published.");

            var deleted = await _db.Photos.DeleteOneAsync(x => x.Id == photo.Id, ct);
            if (deleted.DeletedCount == 0)
                throw new NotFoundException("Photo", photoId);

            // After the record is gone no new score can be saved for it, so this sweep is final.
            var scores = await _db.JuryScores.DeleteManyAsync(x => x.PhotoId == photo.Id, ct);

            foreach (var key in new[] { photo.S3Key, photo.JudgingKey }.Where(k => !string.IsNullOrWhiteSpace(k)).Distinct())
                await _storage.DeleteAsync(key!, CancellationToken.None);

            // Audit trail: who removed which entry, whose it was, and its state at the time.
            _logger.LogWarning(
                "Admin {AdminId} deleted photo {PhotoId} ({EntryCode}, {Theme}, {Status}) of contestant {UserId}; {Scores} jury scores removed",
                adminId, photo.Id, photo.EntryCode, photo.Theme, photo.Status, photo.UserId, scores.DeletedCount);

            return new DeletePhotoResultDto { PhotoId = photo.Id, JuryScoresDeleted = (int)scores.DeletedCount };
        }

        public async Task<AdminUserDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct = default)
        {
            var role = request.Role?.Trim();
            if (role != UserRoles.Admin && role != UserRoles.Jury)
                throw new ValidationException("Role must be 'Admin' or 'Jury'.");

            int? juryNumber = null;
            if (role == UserRoles.Jury)
            {
                juryNumber = request.JuryNumber ?? throw new ValidationException("JuryNumber (1-3) is required for Jury accounts.");
                var taken = await _db.Users.Find(x => x.Role == UserRoles.Jury && x.JuryNumber == juryNumber && x.IsActive).AnyAsync(ct);
                if (taken)
                    throw new ConflictException($"Jury {juryNumber} is already assigned to an active account. Deactivate it first.");
            }

            var email = Guard.NormalizeEmail(request.Email);
            if (await _db.Users.Find(x => x.Email == email).AnyAsync(ct))
                throw new ConflictException("An account with this email already exists.");

            var user = new User
            {
                FullName = request.FullName.Trim(),
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Role = role,
                JuryNumber = juryNumber,
                AcceptedTerms = true,
                TermsAcceptedAt = DateTime.UtcNow
            };

            try
            {
                await _db.Users.InsertOneAsync(user, cancellationToken: ct);
            }
            catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
            {
                throw new ConflictException("An account with this email already exists.");
            }

            return user.ToAdminUserDto(0);
        }

        // ───────────────────────── Photos ─────────────────────────

        public async Task<PagedResult<AdminPhotoDto>> GetPhotosAsync(PhotoFilterRequest filter, CancellationToken ct = default)
        {
            var revealed = await _settings.AreIdentitiesRevealedAsync(await _settings.GetAsync(ct), ct);
            var f = Builders<ContestPhoto>.Filter;
            var query = f.Empty;

            if (filter.Theme.HasValue) query &= f.Eq(x => x.Theme, filter.Theme.Value);
            if (filter.Status.HasValue) query &= f.Eq(x => x.Status, filter.Status.Value);
            if (filter.HasAward.HasValue) query &= f.Eq(x => x.HasAward, filter.HasAward.Value);
            if (!revealed && (!string.IsNullOrWhiteSpace(filter.UserId) || !string.IsNullOrWhiteSpace(filter.Country)))
                throw new BadRequestException("Filtering photographs by contestant or country is available once all juries have submitted their final evaluation.");
            if (!string.IsNullOrWhiteSpace(filter.UserId))
            {
                Guard.ValidId(filter.UserId, "User");
                query &= f.Eq(x => x.UserId, filter.UserId);
            }
            if (!string.IsNullOrWhiteSpace(filter.Country))
                query &= f.Regex(x => x.Country, new BsonRegularExpression($"^{Regex.Escape(filter.Country.Trim())}$", "i"));
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var rx = new BsonRegularExpression(Regex.Escape(filter.Search.Trim()), "i");
                // While blind, only the entry code is searchable: the contestant's own text could identify them.
                query &= revealed
                    ? f.Or(f.Regex(x => x.EntryCode, rx), f.Regex(x => x.Title, rx), f.Regex(x => x.Description, rx),
                           f.Regex(x => x.Location, rx), f.Regex(x => x.Country, rx))
                    : f.Regex(x => x.EntryCode, rx);
            }

            var (skip, take) = Guard.Paging(filter);
            var total = await _db.Photos.CountDocumentsAsync(query, cancellationToken: ct);
            // While blind, order by the random entry code: upload order would put one contestant's photographs side by side.
            var find = _db.Photos.Find(query);
            var sorted = revealed ? find.SortByDescending(x => x.CreatedAt) : find.SortBy(x => x.EntryCode);
            var photos = await sorted.Skip(skip).Limit(take).ToListAsync(ct);
            var owners = revealed ? await UsersByIdAsync(photos.Select(p => p.UserId), ct) : new Dictionary<string, User>();

            return new PagedResult<AdminPhotoDto>
            {
                Items = photos.Select(p => p.ToAdminPhotoDto(_judging.GetUrl(p), owners.GetValueOrDefault(p.UserId), revealed)).ToList(),
                Page = filter.Page,
                PageSize = take,
                TotalCount = total
            };
        }

        public async Task<AdminPhotoDto> GetPhotoAsync(string photoId, CancellationToken ct = default)
        {
            var photo = await GetPhotoEntityAsync(photoId, ct);
            var revealed = await _settings.AreIdentitiesRevealedAsync(await _settings.GetAsync(ct), ct);
            var owner = revealed ? await _db.Users.Find(x => x.Id == photo.UserId).FirstOrDefaultAsync(ct) : null;
            return photo.ToAdminPhotoDto(_judging.GetUrl(photo), owner, revealed);
        }

        public async Task<AdminPhotoDto> ReviewPhotoAsync(string adminId, string photoId, ReviewPhotoRequest request, CancellationToken ct = default)
        {
            var settings = await EnsureSelectionUnlockedAsync(ct);
            var photo = await GetPhotoEntityAsync(photoId, ct);
            var status = request.Status!.Value;

            if (status == PhotoStatus.Selected && photo.Status != PhotoStatus.Selected)
                await EnsureWithinLimitAsync(settings, photo.Theme, additional: 1, ct);

            var now = DateTime.UtcNow;
            await _db.Photos.UpdateOneAsync(x => x.Id == photo.Id, Builders<ContestPhoto>.Update
                .Set(x => x.Status, status)
                .Set(x => x.ReviewedBy, adminId)
                .Set(x => x.ReviewedAt, now)
                .Set(x => x.ReviewNotes, request.Notes?.Trim()), cancellationToken: ct);

            return await GetPhotoAsync(photoId, ct);
        }

        public async Task<BulkReviewResultDto> BulkReviewAsync(string adminId, BulkReviewRequest request, CancellationToken ct = default)
        {
            var settings = await EnsureSelectionUnlockedAsync(ct);
            var status = request.Status!.Value;

            var validIds = request.PhotoIds.Where(id => ObjectId.TryParse(id, out _)).Distinct().ToList();
            var photos = await _db.Photos.Find(x => validIds.Contains(x.Id)).ToListAsync(ct);
            var foundIds = photos.Select(p => p.Id).ToHashSet();

            if (status == PhotoStatus.Selected)
            {
                foreach (var group in photos.Where(p => p.Status != PhotoStatus.Selected).GroupBy(p => p.Theme))
                    await EnsureWithinLimitAsync(settings, group.Key, group.Count(), ct);
            }

            var result = await _db.Photos.UpdateManyAsync(x => foundIds.Contains(x.Id), Builders<ContestPhoto>.Update
                .Set(x => x.Status, status)
                .Set(x => x.ReviewedBy, adminId)
                .Set(x => x.ReviewedAt, DateTime.UtcNow), cancellationToken: ct);

            return new BulkReviewResultDto
            {
                Updated = (int)result.ModifiedCount,
                NotFound = request.PhotoIds.Where(id => !foundIds.Contains(id)).ToList()
            };
        }

        /// <summary>"All remaining photographs within a theme will automatically be treated as Rejected."</summary>
        public async Task<FinalizeSelectionResultDto> FinalizeSelectionAsync(string adminId, PhotoTheme? theme, CancellationToken ct = default)
        {
            await EnsureSelectionUnlockedAsync(ct);
            var rejected = await RejectPendingAsync(adminId, theme, ct);
            return new FinalizeSelectionResultDto { Theme = theme, PendingMarkedRejected = rejected };
        }

        /// <summary>Closes submissions, auto-rejects remaining Pending photos and locks selection for jury scoring.</summary>
        public async Task<ContestSettingsDto> OpenJuryEvaluationAsync(string adminId, CancellationToken ct = default)
        {
            var settings = await _settings.GetAsync(ct);
            if (settings.JuryEvaluationOpen)
                throw new ConflictException("Jury evaluation is already open.");

            var anySelected = await _db.Photos.Find(x => x.Status == PhotoStatus.Selected).AnyAsync(ct);
            if (!anySelected)
                throw new ConflictException("Select at least one photograph before opening jury evaluation.");

            // Juries may only ever see judging copies. Older photographs get theirs from the startup backfill.
            var notReady = await _db.Photos.CountDocumentsAsync(
                x => x.Status == PhotoStatus.Selected && (x.EntryCode == null || x.JudgingKey == null), cancellationToken: ct);
            if (notReady > 0)
                throw new ConflictException($"{notReady} selected photograph(s) do not have a judging copy yet. Wait a minute and try again; if this persists, check the server log.");

            var rejected = await RejectPendingAsync(adminId, null, ct);
            var now = DateTime.UtcNow;

            await _db.ContestSettings.UpdateOneAsync(x => x.Id == settings.Id, Builders<ContestSettings>.Update
                .Set(x => x.SubmissionOpen, false)
                .Set(x => x.JuryEvaluationOpen, true)
                .Set(x => x.JuryEvaluationOpenedAt, now)
                .Set(x => x.UpdatedAt, now)
                .Set(x => x.UpdatedBy, adminId), cancellationToken: ct);

            _logger.LogInformation("Admin {AdminId} opened jury evaluation; {Rejected} pending photos auto-rejected", adminId, rejected);
            return _settings.ToDto(await _settings.GetAsync(ct));
        }

        // ───────────────────────── helpers ─────────────────────────

        private async Task<long> RejectPendingAsync(string adminId, PhotoTheme? theme, CancellationToken ct)
        {
            var f = Builders<ContestPhoto>.Filter;
            var filter = f.Eq(x => x.Status, PhotoStatus.Pending);
            if (theme.HasValue) filter &= f.Eq(x => x.Theme, theme.Value);

            var result = await _db.Photos.UpdateManyAsync(filter, Builders<ContestPhoto>.Update
                .Set(x => x.Status, PhotoStatus.Rejected)
                .Set(x => x.ReviewedBy, adminId)
                .Set(x => x.ReviewedAt, DateTime.UtcNow)
                .Set(x => x.ReviewNotes, "Auto-rejected: not selected"), cancellationToken: ct);
            return result.ModifiedCount;
        }

        private async Task<ContestSettings> EnsureSelectionUnlockedAsync(CancellationToken ct)
        {
            var settings = await _settings.GetAsync(ct);
            if (settings.JuryEvaluationOpen)
                throw new ConflictException("Selection is locked because jury evaluation has started.");
            return settings;
        }

        private async Task EnsureWithinLimitAsync(ContestSettings settings, PhotoTheme theme, int additional, CancellationToken ct)
        {
            if (!settings.SelectionLimits.TryGetValue(theme.ToString(), out var limit)) return;
            var current = await CountAsync(theme, PhotoStatus.Selected, ct);
            if (current + additional > limit)
                throw new ConflictException($"Selection limit for {theme} is {limit}; {current} already selected.");
        }

        private async Task<ContestPhoto> GetPhotoEntityAsync(string photoId, CancellationToken ct)
        {
            Guard.ValidId(photoId, "Photo");
            return await _db.Photos.Find(x => x.Id == photoId).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("Photo", photoId);
        }

        private async Task<Dictionary<string, User>> UsersByIdAsync(IEnumerable<string> ids, CancellationToken ct)
        {
            var list = ids.Distinct().ToList();
            if (list.Count == 0) return new();
            var users = await _db.Users.Find(x => list.Contains(x.Id)).ToListAsync(ct);
            return users.ToDictionary(u => u.Id);
        }

        private async Task<Dictionary<string, int>> PhotoCountsAsync(List<string> userIds, CancellationToken ct)
        {
            if (userIds.Count == 0) return new();
            var ownerIds = await _db.Photos.Find(x => userIds.Contains(x.UserId)).Project(x => x.UserId).ToListAsync(ct);
            return ownerIds.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        }
    }
}
