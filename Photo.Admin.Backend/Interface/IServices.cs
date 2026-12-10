using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Models;
using Photo.Admin.Backend.Services;

namespace Photo.Admin.Backend.Interface
{
    public interface IStorageService
    {
        Task<StoredFile> UploadImageAsync(IFormFile file, string ownerId, CancellationToken ct = default);

        /// <summary>
        /// Stores bytes under an exact key (used for judging copies). <paramref name="downloadFileName"/> becomes the
        /// file name browsers use when the image is downloaded (S3 Content-Disposition; ignored by local storage).
        /// </summary>
        Task PutAsync(string key, byte[] data, string contentType, string? downloadFileName, CancellationToken ct = default);

        /// <summary>Reads a stored object (used to build judging copies for photographs uploaded before this feature).</summary>
        Task<byte[]> ReadAsync(string key, CancellationToken ct = default);

        Task DeleteAsync(string key, CancellationToken ct = default);
        string GetReadUrl(string key);
    }

    /// <summary>Contestant numbers and blind-judging photo entry codes (see <see cref="EntryCodeFormat"/>).</summary>
    public interface IEntryCodeService
    {
        /// <summary>Next contestant number for the current edition, e.g. "DJMPC27-00256" (atomic, never reused).</summary>
        Task<string> NextContestantNumberAsync(CancellationToken ct = default);

        /// <summary>A random entry code, e.g. "WP-27-7K4Q9", not used by any other photograph.</summary>
        Task<string> NewEntryCodeAsync(PhotoTheme theme, CancellationToken ct = default);
    }

    /// <summary>Metadata-free copies of contest photographs for blind judging.</summary>
    public interface IJudgingImageService
    {
        /// <summary>Strips metadata from <paramref name="original"/>, stores it under a neutral key and returns that key.</summary>
        Task<string> CreateAsync(byte[] original, string entryCode, CancellationToken ct = default);

        /// <summary>URL of the judging copy, or empty when it does not exist yet (never falls back to the original).</summary>
        string GetUrl(ContestPhoto photo);
    }

    public interface IEmailSender
    {
        Task SendPasswordResetAsync(string toEmail, string fullName, string resetLink, CancellationToken ct = default);
    }

    public interface IContestSettingsService
    {
        Task<ContestSettings> GetAsync(CancellationToken ct = default);
        Task EnsureSubmissionOpenAsync(CancellationToken ct = default);
        Task<ContestSettingsDto> UpdateAsync(UpdateContestSettingsRequest request, string adminId, CancellationToken ct = default);
        ContestSettingsDto ToDto(ContestSettings settings);

        /// <summary>
        /// Blind judging ends — and photographer identities become visible to Admin — only once jury evaluation is open
        /// and every jury (1-3) has made its final submission, or results are published.
        /// </summary>
        Task<bool> AreIdentitiesRevealedAsync(ContestSettings settings, CancellationToken ct = default);
    }

    public interface IAuthService
    {
        Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
        Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
        Task<EmailAvailabilityResponse> CheckEmailAvailabilityAsync(EmailAvailabilityRequest request, CancellationToken ct = default);
        Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default);
        Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
        Task ChangePasswordAsync(string userId, ChangePasswordRequest request, CancellationToken ct = default);
    }

    public interface IUserProfileService
    {
        Task<UserProfileDto> GetProfileAsync(string userId, CancellationToken ct = default);
        Task<UserProfileDto> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken ct = default);
        Task<UserDashboardDto> GetDashboardAsync(string userId, CancellationToken ct = default);
    }

    public interface IPhotoService
    {
        Task<List<PhotoDto>> GetMyPhotosAsync(string userId, CancellationToken ct = default);
        Task<PhotoDto> GetMyPhotoAsync(string userId, string photoId, CancellationToken ct = default);
        Task<PhotoDto> UploadAsync(string userId, PhotoUploadRequest request, CancellationToken ct = default);
        Task<PhotoDto> UpdateAsync(string userId, string photoId, PhotoUpdateRequest request, CancellationToken ct = default);
        Task DeleteAsync(string userId, string photoId, CancellationToken ct = default);
    }

    public interface IAdminService
    {
        Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default);

        Task<PagedResult<AdminUserDto>> GetUsersAsync(UserFilterRequest filter, CancellationToken ct = default);
        Task<AdminUserDetailDto> GetUserDetailAsync(string userId, CancellationToken ct = default);
        Task SetUserActiveAsync(string adminId, string userId, bool isActive, CancellationToken ct = default);
        Task<AdminUserDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct = default);

        Task<PagedResult<AdminPhotoDto>> GetPhotosAsync(PhotoFilterRequest filter, CancellationToken ct = default);
        Task<AdminPhotoDto> GetPhotoAsync(string photoId, CancellationToken ct = default);
        Task<AdminPhotoDto> ReviewPhotoAsync(string adminId, string photoId, ReviewPhotoRequest request, CancellationToken ct = default);
        Task<BulkReviewResultDto> BulkReviewAsync(string adminId, BulkReviewRequest request, CancellationToken ct = default);
        Task<FinalizeSelectionResultDto> FinalizeSelectionAsync(string adminId, PhotoTheme? theme, CancellationToken ct = default);
        Task<DeletePhotoResultDto> DeletePhotoAsync(string adminId, string photoId, CancellationToken ct = default);

        Task<ContestSettingsDto> OpenJuryEvaluationAsync(string adminId, CancellationToken ct = default);
    }

    public interface IJuryService
    {
        Task<PagedResult<JuryPhotoDto>> GetPhotosAsync(string juryUserId, JuryPhotoFilterRequest filter, CancellationToken ct = default);
        /// <param name="entryCode">The photograph's entry code (jury routes never use database ids).</param>
        Task<JuryPhotoDto> GetPhotoAsync(string juryUserId, string entryCode, CancellationToken ct = default);
        Task<JuryPhotoDto> SaveScoreAsync(string juryUserId, string entryCode, SaveScoreRequest request, CancellationToken ct = default);
        Task<JuryProgressDto> GetProgressAsync(string juryUserId, CancellationToken ct = default);
        Task<JuryProgressDto> SubmitFinalAsync(string juryUserId, CancellationToken ct = default);
    }

    public interface IEvaluationService
    {
        Task<PagedResult<JuryScoreDetailDto>> GetScoresAsync(ScoreQueryRequest query, CancellationToken ct = default);
        Task<List<PhotoScoreSummaryDto>> GetRankingsAsync(PhotoTheme? theme, CancellationToken ct = default);
        Task<List<JuryStatusDto>> GetJuryStatusAsync(CancellationToken ct = default);
        Task<byte[]> ExportRankingsCsvAsync(PhotoTheme? theme, CancellationToken ct = default);
        Task<ContestSettingsDto> PublishResultsAsync(string adminId, CancellationToken ct = default);
        Task<ContestSettingsDto> UnpublishResultsAsync(string adminId, CancellationToken ct = default);
        Task<List<PublishedResultDto>> GetPublishedResultsAsync(CancellationToken ct = default);
    }
}
