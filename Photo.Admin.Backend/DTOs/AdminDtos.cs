using System.ComponentModel.DataAnnotations;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.DTOs
{
    public class PagedResult<T>
    {
        public List<T> Items { get; set; } = new();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public long TotalCount { get; set; }
        public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    }

    public abstract class PagedQuery
    {
        [Range(1, int.MaxValue)]
        public int Page { get; set; } = 1;

        [Range(1, 200)]
        public int PageSize { get; set; } = 20;
    }

    public class PhotoFilterRequest : PagedQuery
    {
        public PhotoTheme? Theme { get; set; }
        public PhotoStatus? Status { get; set; }

        /// <summary>
        /// While judging is blind: matches the entry code only. After identities are revealed: also title,
        /// description, location or country (case-insensitive).
        /// </summary>
        [StringLength(100)]
        public string? Search { get; set; }

        /// <summary>Only allowed after identities are revealed (it would link a contestant to entry codes).</summary>
        public string? UserId { get; set; }

        /// <summary>Only allowed after identities are revealed.</summary>
        [StringLength(100)]
        public string? Country { get; set; }

        public bool? HasAward { get; set; }
    }

    public class UserFilterRequest : PagedQuery
    {
        /// <summary>Matches full name, email, mobile number or contestant number.</summary>
        [StringLength(100)]
        public string? Search { get; set; }

        public string? Role { get; set; }
        public bool? IsActive { get; set; }
    }

    public class AdminUserDto : UserProfileDto
    {
        public bool IsActive { get; set; }
        public int PhotoCount { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public DateTime? TermsAcceptedAt { get; set; }
        public string? TermsAcceptedEdition { get; set; }
    }

    public class AdminUserDetailDto
    {
        public AdminUserDto User { get; set; } = new();

        /// <summary>All of the contestant's photographs (always returned to Admin, including during blind judging).</summary>
        public List<AdminPhotoDto> Photos { get; set; } = new();

        /// <summary>Kept for API compatibility; always false now that Admin always sees a contestant's photographs.</summary>
        public bool PhotosHidden { get; set; }
    }

    /// <summary>
    /// A photograph as Admin sees it. While judging is blind (<see cref="IdentityRevealed"/> = false) it carries only
    /// the entry code, the metadata-free judging image and curation fields; everything that could identify the
    /// photographer — or group photographs by photographer — is null.
    /// </summary>
    public class AdminPhotoDto
    {
        public string Id { get; set; } = string.Empty;
        public string? EntryCode { get; set; }
        public PhotoTheme Theme { get; set; }
        public PhotoStatus Status { get; set; }
        public bool HasAward { get; set; }

        /// <summary>Judging copy (metadata removed). Empty while the copy is still being prepared.</summary>
        public string ImageUrl { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewNotes { get; set; }

        public bool IdentityRevealed { get; set; }

        // ── Only after identities are revealed ──
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? Country { get; set; }
        public string? Location { get; set; }
        public string? CameraModel { get; set; }
        public string? AwardDetails { get; set; }
        public string? OriginalFileName { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UserId { get; set; }
        public string? ContestantNumber { get; set; }
        public string? PhotographerName { get; set; }
        public string? PhotographerEmail { get; set; }
    }

    public class ReviewPhotoRequest
    {
        [Required]
        public PhotoStatus? Status { get; set; }

        [StringLength(500)]
        public string? Notes { get; set; }
    }

    public class BulkReviewRequest
    {
        [Required, MinLength(1), MaxLength(500)]
        public List<string> PhotoIds { get; set; } = new();

        [Required]
        public PhotoStatus? Status { get; set; }
    }

    public class BulkReviewResultDto
    {
        public int Updated { get; set; }
        public List<string> NotFound { get; set; } = new();
    }

    public class ThemeStatsDto
    {
        public PhotoTheme Theme { get; set; }
        public long TotalSubmissions { get; set; }
        public long Selected { get; set; }
        public long Rejected { get; set; }
        public long Pending { get; set; }
        public int? SelectionLimit { get; set; }
    }

    public class AdminDashboardDto
    {
        public long TotalParticipants { get; set; }
        public long TotalSubmissions { get; set; }
        public long TotalSelected { get; set; }
        public long TotalRejected { get; set; }
        public long TotalPending { get; set; }
        public List<ThemeStatsDto> Themes { get; set; } = new();
        public ContestSettingsDto Settings { get; set; } = new();
    }

    /// <summary>Creates an Admin or Jury account (participants self-register).</summary>
    public class CreateStaffRequest
    {
        [Required, StringLength(100, MinimumLength = 2)]
        public string FullName { get; set; } = string.Empty;

        [Required, EmailAddress, StringLength(254)]
        public string Email { get; set; } = string.Empty;

        [Required, RegularExpression(ValidationPatterns.Password, ErrorMessage = ValidationPatterns.PasswordMessage)]
        public string Password { get; set; } = string.Empty;

        /// <summary>"Admin" or "Jury".</summary>
        [Required]
        public string Role { get; set; } = UserRoles.Jury;

        /// <summary>Required when Role = Jury (1, 2 or 3).</summary>
        [Range(JuryPanel.MinJuryNumber, JuryPanel.MaxJuryNumber)]
        public int? JuryNumber { get; set; }
    }

    /// <summary>What was removed when an admin deleted a photograph.</summary>
    public class DeletePhotoResultDto
    {
        public string PhotoId { get; set; } = string.Empty;
        public int JuryScoresDeleted { get; set; }
    }

    public class SetUserActiveRequest
    {
        [Required]
        public bool? IsActive { get; set; }
    }

    public class ContestSettingsDto
    {
        public bool SubmissionOpen { get; set; }
        public bool SubmissionWindowOpenNow { get; set; }
        public DateTime? SubmissionDeadline { get; set; }
        public bool JuryEvaluationOpen { get; set; }
        public DateTime? JuryEvaluationOpenedAt { get; set; }
        public bool ResultsPublished { get; set; }
        public DateTime? ResultsPublishedAt { get; set; }
        public decimal MaxScore { get; set; }
        public int WinnersPerTheme { get; set; }
        public Dictionary<string, int> SelectionLimits { get; set; } = new();
    }

    public class UpdateContestSettingsRequest
    {
        [Required]
        public bool? SubmissionOpen { get; set; }

        public DateTime? SubmissionDeadline { get; set; }

        [Range(1, 1000)]
        public decimal MaxScore { get; set; } = 10m;

        [Range(1, 100)]
        public int WinnersPerTheme { get; set; } = 3;

        /// <summary>Optional max Selected per theme, e.g. { "Nature": 100, "Wildlife": 250, "AerialView": 400 }.</summary>
        public Dictionary<string, int>? SelectionLimits { get; set; }
    }

    public class FinalizeSelectionResultDto
    {
        public PhotoTheme? Theme { get; set; }
        public long PendingMarkedRejected { get; set; }
    }
}
