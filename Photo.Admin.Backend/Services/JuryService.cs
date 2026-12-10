using MongoDB.Driver;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Jury scoring. Every query is scoped to the caller's own JuryNumber, so a jury member can never
    /// read another jury's scores, and photographer identity is never returned.
    /// Blind judging: photographs are addressed by their entry code (never the database id, whose embedded
    /// timestamp would reveal upload order) and listed in entry-code order, which is random within a theme.
    /// </summary>
    public class JuryService : IJuryService
    {
        private readonly MongoDbContext _db;
        private readonly IJudgingImageService _judging;
        private readonly IContestSettingsService _settings;
        private readonly ILogger<JuryService> _logger;

        public JuryService(MongoDbContext db, IJudgingImageService judging, IContestSettingsService settings, ILogger<JuryService> logger)
        {
            _db = db;
            _judging = judging;
            _settings = settings;
            _logger = logger;
        }

        public async Task<PagedResult<JuryPhotoDto>> GetPhotosAsync(string juryUserId, JuryPhotoFilterRequest filter, CancellationToken ct = default)
        {
            var jury = await GetJuryAsync(juryUserId, ct);
            await EnsureEvaluationOpenAsync(ct);
            var juryNumber = jury.JuryNumber!.Value;

            var f = Builders<ContestPhoto>.Filter;
            var query = f.Eq(x => x.Status, PhotoStatus.Selected);
            if (filter.Theme.HasValue) query &= f.Eq(x => x.Theme, filter.Theme.Value);

            if (filter.Scored.HasValue)
            {
                var scoredIds = await _db.JuryScores.Find(s => s.JuryNumber == juryNumber)
                    .Project(s => s.PhotoId).ToListAsync(ct);
                query &= filter.Scored.Value ? f.In(x => x.Id, scoredIds) : f.Nin(x => x.Id, scoredIds);
            }

            var (skip, take) = Guard.Paging(filter);
            var total = await _db.Photos.CountDocumentsAsync(query, cancellationToken: ct);
            var photos = await _db.Photos.Find(query).SortBy(x => x.Theme).ThenBy(x => x.EntryCode)
                .Skip(skip).Limit(take).ToListAsync(ct);

            var ids = photos.Select(p => p.Id).ToList();
            var myScores = (await _db.JuryScores.Find(s => s.JuryNumber == juryNumber && ids.Contains(s.PhotoId)).ToListAsync(ct))
                .ToDictionary(s => s.PhotoId);

            return new PagedResult<JuryPhotoDto>
            {
                Items = photos.Select(p => p.ToJuryPhotoDto(_judging.GetUrl(p), myScores.GetValueOrDefault(p.Id))).ToList(),
                Page = filter.Page,
                PageSize = take,
                TotalCount = total
            };
        }

        public async Task<JuryPhotoDto> GetPhotoAsync(string juryUserId, string entryCode, CancellationToken ct = default)
        {
            var jury = await GetJuryAsync(juryUserId, ct);
            await EnsureEvaluationOpenAsync(ct);
            var photo = await GetSelectedPhotoAsync(entryCode, ct);

            var myScore = await _db.JuryScores.Find(s => s.PhotoId == photo.Id && s.JuryNumber == jury.JuryNumber!.Value)
                .FirstOrDefaultAsync(ct);
            return photo.ToJuryPhotoDto(_judging.GetUrl(photo), myScore);
        }

        public async Task<JuryPhotoDto> SaveScoreAsync(string juryUserId, string entryCode, SaveScoreRequest request, CancellationToken ct = default)
        {
            var jury = await GetJuryAsync(juryUserId, ct);
            var settings = await EnsureEvaluationOpenAsync(ct);

            if (jury.JuryFinalSubmittedAt.HasValue)
                throw new ConflictException("Your evaluation has been finally submitted; scores can no longer be changed.");

            var score = Math.Round(request.Score!.Value, 2, MidpointRounding.AwayFromZero);
            if (score < 0 || score > settings.MaxScore)
                throw new ValidationException($"Score must be between 0 and {settings.MaxScore}.");

            var photo = await GetSelectedPhotoAsync(entryCode, ct);
            var juryNumber = jury.JuryNumber!.Value;
            var now = DateTime.UtcNow;
            var comments = string.IsNullOrWhiteSpace(request.Comments) ? null : request.Comments.Trim();

            // Upsert keyed on (PhotoId, JuryNumber) — backed by a unique index.
            await _db.JuryScores.UpdateOneAsync(
                s => s.PhotoId == photo.Id && s.JuryNumber == juryNumber,
                Builders<JuryScore>.Update
                    .Set(s => s.Score, score)
                    .Set(s => s.Comments, comments)
                    .Set(s => s.JuryUserId, jury.Id)
                    .Set(s => s.Theme, photo.Theme)
                    .Set(s => s.UpdatedAt, now)
                    .SetOnInsert(s => s.CreatedAt, now),
                new UpdateOptions { IsUpsert = true }, ct);

            var saved = await _db.JuryScores.Find(s => s.PhotoId == photo.Id && s.JuryNumber == juryNumber).FirstOrDefaultAsync(ct);
            return photo.ToJuryPhotoDto(_judging.GetUrl(photo), saved);
        }

        public async Task<JuryProgressDto> GetProgressAsync(string juryUserId, CancellationToken ct = default)
        {
            var jury = await GetJuryAsync(juryUserId, ct);
            var settings = await _settings.GetAsync(ct);
            return await BuildProgressAsync(jury, settings, ct);
        }

        public async Task<JuryProgressDto> SubmitFinalAsync(string juryUserId, CancellationToken ct = default)
        {
            var jury = await GetJuryAsync(juryUserId, ct);
            var settings = await EnsureEvaluationOpenAsync(ct);

            if (jury.JuryFinalSubmittedAt.HasValue)
                throw new ConflictException("Your evaluation has already been finally submitted.");

            var progress = await BuildProgressAsync(jury, settings, ct);
            if (progress.Remaining > 0)
                throw new ConflictException($"Please score all photographs before final submission ({progress.Remaining} remaining).");

            var now = DateTime.UtcNow;
            var result = await _db.Users.UpdateOneAsync(
                x => x.Id == jury.Id && x.JuryFinalSubmittedAt == null,
                Builders<User>.Update.Set(x => x.JuryFinalSubmittedAt, now).Set(x => x.UpdatedAt, now),
                cancellationToken: ct);
            if (result.ModifiedCount == 0)
                throw new ConflictException("Your evaluation has already been finally submitted.");

            _logger.LogInformation("Jury {JuryNumber} ({UserId}) submitted final evaluation", jury.JuryNumber, jury.Id);
            jury.JuryFinalSubmittedAt = now;
            return await BuildProgressAsync(jury, settings, ct);
        }

        // ───────────────────────── helpers ─────────────────────────

        private async Task<JuryProgressDto> BuildProgressAsync(User jury, ContestSettings settings, CancellationToken ct)
        {
            var juryNumber = jury.JuryNumber!.Value;
            var dto = new JuryProgressDto
            {
                JuryNumber = juryNumber,
                MaxScore = settings.MaxScore,
                EvaluationOpen = settings.JuryEvaluationOpen,
                IsFinalSubmitted = jury.JuryFinalSubmittedAt.HasValue,
                FinalSubmittedAt = jury.JuryFinalSubmittedAt
            };

            foreach (var theme in Enum.GetValues<PhotoTheme>())
            {
                var t = new ThemeProgressDto
                {
                    Theme = theme,
                    TotalPhotos = await _db.Photos.CountDocumentsAsync(x => x.Status == PhotoStatus.Selected && x.Theme == theme, cancellationToken: ct),
                    ScoredPhotos = await _db.JuryScores.CountDocumentsAsync(s => s.JuryNumber == juryNumber && s.Theme == theme, cancellationToken: ct)
                };
                dto.Themes.Add(t);
            }

            dto.TotalPhotos = dto.Themes.Sum(t => t.TotalPhotos);
            dto.ScoredPhotos = dto.Themes.Sum(t => t.ScoredPhotos);
            return dto;
        }

        private async Task<User> GetJuryAsync(string userId, CancellationToken ct)
        {
            Guard.ValidId(userId, "User");
            var user = await _db.Users.Find(x => x.Id == userId).FirstOrDefaultAsync(ct);
            if (user == null || !user.IsActive || user.Role != UserRoles.Jury || user.JuryNumber == null)
                throw new ForbiddenException("Only active jury members can access jury evaluation.");
            return user;
        }

        private async Task<ContestSettings> EnsureEvaluationOpenAsync(CancellationToken ct)
        {
            var settings = await _settings.GetAsync(ct);
            if (!settings.JuryEvaluationOpen)
                throw new ForbiddenException("Jury evaluation has not been opened by the admin yet.");
            return settings;
        }

        private async Task<ContestPhoto> GetSelectedPhotoAsync(string entryCode, CancellationToken ct)
        {
            var code = EntryCodeFormat.NormalizeEntryCode(entryCode) ?? throw new NotFoundException("Photo", entryCode ?? string.Empty);
            return await _db.Photos.Find(x => x.EntryCode == code && x.Status == PhotoStatus.Selected).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("Photo", code);
        }
    }
}
