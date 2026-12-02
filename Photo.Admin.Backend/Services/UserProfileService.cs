using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    public class UserProfileService : IUserProfileService
    {
        private readonly MongoDbContext _db;
        private readonly IContestSettingsService _settings;
        private readonly IStorageService _storage;
        private readonly PhotoUploadOptions _uploadOptions;

        public UserProfileService(MongoDbContext db, IContestSettingsService settings, IStorageService storage, IOptions<PhotoUploadOptions> uploadOptions)
        {
            _db = db;
            _settings = settings;
            _storage = storage;
            _uploadOptions = uploadOptions.Value;
        }

        public async Task<UserProfileDto> GetProfileAsync(string userId, CancellationToken ct = default)
            => (await GetActiveUserAsync(userId, ct)).ToProfileDto();

        public async Task<UserProfileDto> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken ct = default)
        {
            var user = await GetActiveUserAsync(userId, ct);

            // Participants may only edit while submissions are open; staff can always edit.
            if (user.Role == UserRoles.User)
                await _settings.EnsureSubmissionOpenAsync(ct);

            user.FullName = request.FullName.Trim();
            user.Age = request.Age;
            user.Gender = request.Gender;
            user.Address = request.Address.Trim();
            user.Country = request.Country.Trim();
            user.State = request.State.Trim();
            user.Pincode = request.Pincode.Trim();
            user.PhotographyClub = string.IsNullOrWhiteSpace(request.PhotographyClub) ? null : request.PhotographyClub.Trim();
            user.IsdCode = request.IsdCode.Trim();
            user.MobileNumber = request.MobileNumber.Trim();
            user.UpdatedAt = DateTime.UtcNow;

            await _db.Users.UpdateOneAsync(x => x.Id == user.Id, Builders<User>.Update
                .Set(x => x.FullName, user.FullName)
                .Set(x => x.Age, user.Age)
                .Set(x => x.Gender, user.Gender)
                .Set(x => x.Address, user.Address)
                .Set(x => x.Country, user.Country)
                .Set(x => x.State, user.State)
                .Set(x => x.Pincode, user.Pincode)
                .Set(x => x.PhotographyClub, user.PhotographyClub)
                .Set(x => x.IsdCode, user.IsdCode)
                .Set(x => x.MobileNumber, user.MobileNumber)
                .Set(x => x.UpdatedAt, user.UpdatedAt), cancellationToken: ct);

            return user.ToProfileDto();
        }

        public async Task<UserDashboardDto> GetDashboardAsync(string userId, CancellationToken ct = default)
        {
            var user = await GetActiveUserAsync(userId, ct);
            var settings = await _settings.GetAsync(ct);
            var open = settings.IsSubmissionWindowOpen(DateTime.UtcNow);

            var photos = await _db.Photos.Find(x => x.UserId == user.Id)
                .SortByDescending(x => x.CreatedAt).ToListAsync(ct);

            return new UserDashboardDto
            {
                Profile = user.ToProfileDto(),
                PhotoCount = photos.Count,
                MaxPhotos = _uploadOptions.MaxPhotosPerUser,
                RemainingUploads = Math.Max(0, _uploadOptions.MaxPhotosPerUser - photos.Count),
                RequiresInitialPhotoUpload = user.Role == UserRoles.User && photos.Count == 0,
                SubmissionOpen = open,
                SubmissionDeadline = settings.SubmissionDeadline,
                Photos = photos.Select(p => new PhotoDto().FillPhoto(p, _storage.GetReadUrl(p.S3Key),
                    isEditable: open && p.Status == PhotoStatus.Pending)).ToList()
            };
        }

        private async Task<User> GetActiveUserAsync(string userId, CancellationToken ct)
        {
            Guard.ValidId(userId, "User");
            var user = await _db.Users.Find(x => x.Id == userId).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("User", userId);
            if (!user.IsActive)
                throw new ForbiddenException("Your account is deactivated. Please contact support.");
            return user;
        }
    }
}
