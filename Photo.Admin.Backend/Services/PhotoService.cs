using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <summary>Participant-facing photo operations (own photos only).</summary>
    public class PhotoService : IPhotoService
    {
        private readonly MongoDbContext _db;
        private readonly IStorageService _storage;
        private readonly IContestSettingsService _settings;
        private readonly PhotoUploadOptions _options;
        private readonly ILogger<PhotoService> _logger;

        public PhotoService(MongoDbContext db, IStorageService storage, IContestSettingsService settings,
            IOptions<PhotoUploadOptions> options, ILogger<PhotoService> logger)
        {
            _db = db;
            _storage = storage;
            _settings = settings;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<List<PhotoDto>> GetMyPhotosAsync(string userId, CancellationToken ct = default)
        {
            var open = (await _settings.GetAsync(ct)).IsSubmissionWindowOpen(DateTime.UtcNow);
            var photos = await _db.Photos.Find(x => x.UserId == userId).SortByDescending(x => x.CreatedAt).ToListAsync(ct);
            return photos.Select(p => ToDto(p, open)).ToList();
        }

        public async Task<PhotoDto> GetMyPhotoAsync(string userId, string photoId, CancellationToken ct = default)
        {
            var open = (await _settings.GetAsync(ct)).IsSubmissionWindowOpen(DateTime.UtcNow);
            return ToDto(await GetOwnedAsync(userId, photoId, ct), open);
        }

        public async Task<PhotoDto> UploadAsync(string userId, PhotoUploadRequest request, CancellationToken ct = default)
        {
            await EnsureActiveParticipantAsync(userId, ct);
            await _settings.EnsureSubmissionOpenAsync(ct);
            ValidateAward(request.HasAward, request.AwardDetails);

            var count = await _db.Photos.CountDocumentsAsync(x => x.UserId == userId, cancellationToken: ct);
            if (count >= _options.MaxPhotosPerUser)
                throw new ConflictException($"You can upload a maximum of {_options.MaxPhotosPerUser} photographs.");

            var stored = await _storage.UploadImageAsync(request.Image!, userId, ct);

            var photo = new ContestPhoto
            {
                UserId = userId,
                Theme = request.Theme!.Value,
                Title = request.Title.Trim(),
                Description = request.Description.Trim(),
                Country = request.Country.Trim(),
                Location = request.Location.Trim(),
                HasAward = request.HasAward!.Value,
                AwardDetails = request.HasAward == true ? request.AwardDetails?.Trim() : null,
                S3Key = stored.Key,
                OriginalFileName = stored.OriginalFileName,
                ContentType = stored.ContentType,
                FileSizeBytes = stored.SizeBytes
            };

            try
            {
                await _db.Photos.InsertOneAsync(photo, cancellationToken: ct);
            }
            catch
            {
                await _storage.DeleteAsync(stored.Key, CancellationToken.None); // roll back the S3 upload
                throw;
            }

            _logger.LogInformation("User {UserId} uploaded photo {PhotoId}", userId, photo.Id);
            return ToDto(photo, submissionOpen: true);
        }

        public async Task<PhotoDto> UpdateAsync(string userId, string photoId, PhotoUpdateRequest request, CancellationToken ct = default)
        {
            await EnsureActiveParticipantAsync(userId, ct);
            await _settings.EnsureSubmissionOpenAsync(ct);
            ValidateAward(request.HasAward, request.AwardDetails);

            var photo = await GetOwnedAsync(userId, photoId, ct);
            EnsureEditable(photo);

            string? oldKey = null;
            if (request.Image != null)
            {
                var stored = await _storage.UploadImageAsync(request.Image, userId, ct);
                oldKey = photo.S3Key;
                photo.S3Key = stored.Key;
                photo.OriginalFileName = stored.OriginalFileName;
                photo.ContentType = stored.ContentType;
                photo.FileSizeBytes = stored.SizeBytes;
            }

            photo.Theme = request.Theme!.Value;
            photo.Title = request.Title.Trim();
            photo.Description = request.Description.Trim();
            photo.Country = request.Country.Trim();
            photo.Location = request.Location.Trim();
            photo.HasAward = request.HasAward!.Value;
            photo.AwardDetails = photo.HasAward ? request.AwardDetails?.Trim() : null;
            photo.UpdatedAt = DateTime.UtcNow;

            // Only replace if still Pending, guarding against a concurrent admin review.
            var result = await _db.Photos.ReplaceOneAsync(
                x => x.Id == photo.Id && x.UserId == userId && x.Status == PhotoStatus.Pending, photo, cancellationToken: ct);

            if (result.ModifiedCount == 0)
            {
                if (oldKey != null) await _storage.DeleteAsync(photo.S3Key, CancellationToken.None);
                throw new ConflictException("This photograph has already been reviewed and can no longer be edited.");
            }

            if (oldKey != null) await _storage.DeleteAsync(oldKey, ct);
            return ToDto(photo, submissionOpen: true);
        }

        public async Task DeleteAsync(string userId, string photoId, CancellationToken ct = default)
        {
            await EnsureActiveParticipantAsync(userId, ct);
            await _settings.EnsureSubmissionOpenAsync(ct);

            var photo = await GetOwnedAsync(userId, photoId, ct);
            EnsureEditable(photo);

            var count = await _db.Photos.CountDocumentsAsync(x => x.UserId == userId, cancellationToken: ct);
            if (count <= 1)
                throw new ConflictException("At least one photograph is required. Upload another before deleting this one, or update it instead.");

            var result = await _db.Photos.DeleteOneAsync(
                x => x.Id == photo.Id && x.UserId == userId && x.Status == PhotoStatus.Pending, ct);
            if (result.DeletedCount == 0)
                throw new ConflictException("This photograph has already been reviewed and can no longer be deleted.");

            await _storage.DeleteAsync(photo.S3Key, ct);
        }

        private async Task<ContestPhoto> GetOwnedAsync(string userId, string photoId, CancellationToken ct)
        {
            Guard.ValidId(photoId, "Photo");
            // NotFound (not Forbidden) for other users' photos so ids can't be probed.
            return await _db.Photos.Find(x => x.Id == photoId && x.UserId == userId).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("Photo", photoId);
        }

        private async Task EnsureActiveParticipantAsync(string userId, CancellationToken ct)
        {
            Guard.ValidId(userId, "User");
            var ok = await _db.Users.Find(x => x.Id == userId && x.IsActive && x.Role == UserRoles.User).AnyAsync(ct);
            if (!ok) throw new ForbiddenException("Only active participants can upload photographs.");
        }

        private static void EnsureEditable(ContestPhoto photo)
        {
            if (photo.Status != PhotoStatus.Pending)
                throw new ConflictException("This photograph has already been reviewed and can no longer be changed.");
        }

        private static void ValidateAward(bool? hasAward, string? details)
        {
            if (hasAward == false && !string.IsNullOrWhiteSpace(details))
                throw new ValidationException("Award details should only be provided when HasAward is true.");
        }

        private PhotoDto ToDto(ContestPhoto p, bool submissionOpen) =>
            new PhotoDto().FillPhoto(p, _storage.GetReadUrl(p.S3Key), submissionOpen && p.Status == PhotoStatus.Pending);
    }
}
