using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Models;
using Photo.Admin.Backend.Services;

namespace Photo.Admin.Backend.Interface
{
    public interface IStorageService
    {
        Task<StoredFile> UploadImageAsync(IFormFile file, string ownerId, CancellationToken ct = default);
        Task DeleteAsync(string key, CancellationToken ct = default);
        string GetReadUrl(string key);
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
    }

    public interface IAuthService
    {
        Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
        Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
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

        Task<ContestSettingsDto> OpenJuryEvaluationAsync(string adminId, CancellationToken ct = default);
    }

    public interface IJuryService
    {
        Task<PagedResult<JuryPhotoDto>> GetPhotosAsync(string juryUserId, JuryPhotoFilterRequest filter, CancellationToken ct = default);
        Task<JuryPhotoDto> GetPhotoAsync(string juryUserId, string photoId, CancellationToken ct = default);
        Task<JuryPhotoDto> SaveScoreAsync(string juryUserId, string photoId, SaveScoreRequest request, CancellationToken ct = default);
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
