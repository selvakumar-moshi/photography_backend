using System.ComponentModel.DataAnnotations;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.DTOs
{
    public class UserProfileDto
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public int? Age { get; set; }
        public Gender? Gender { get; set; }
        public string? Address { get; set; }
        public string? Country { get; set; }
        public string? State { get; set; }
        public string? Pincode { get; set; }
        public string? PhotographyClub { get; set; }
        public string? IsdCode { get; set; }
        public string? MobileNumber { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;

        /// <summary>Contestants only, e.g. "DJMPC27-00255".</summary>
        public string? ContestantNumber { get; set; }

        // Registration-form details (null for accounts created before these fields existed, and for staff)
        public string? Salutation { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public DateOnly? DateOfBirth { get; set; }
        public List<string>? PhotographicHonours { get; set; }
        public string? City { get; set; }
        public string? CountryCode { get; set; }
        public string? MobileCountryCode { get; set; }
        public int? JuryNumber { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>Email and password are not editable here (use change-password).</summary>
    public class UpdateProfileRequest
    {
        [Required, StringLength(100, MinimumLength = 2)]
        public string FullName { get; set; } = string.Empty;

        [Required, Range(5, 120)]
        public int? Age { get; set; }

        [Required]
        public Gender? Gender { get; set; }

        [Required, StringLength(300)]
        public string Address { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string Country { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string State { get; set; } = string.Empty;

        [Required, RegularExpression(ValidationPatterns.Pincode, ErrorMessage = "Invalid pincode.")]
        public string Pincode { get; set; } = string.Empty;

        [StringLength(150)]
        public string? PhotographyClub { get; set; }

        [Required, RegularExpression(ValidationPatterns.IsdCode, ErrorMessage = "ISD code must look like +91.")]
        public string IsdCode { get; set; } = string.Empty;

        [Required, RegularExpression(ValidationPatterns.Mobile, ErrorMessage = "Mobile number must be 6-15 digits.")]
        public string MobileNumber { get; set; } = string.Empty;
    }

    public class UserDashboardDto
    {
        public UserProfileDto Profile { get; set; } = new();
        public int PhotoCount { get; set; }
        public int MaxPhotos { get; set; }
        public int RemainingUploads { get; set; }
        public bool RequiresInitialPhotoUpload { get; set; }
        public bool SubmissionOpen { get; set; }
        public DateTime? SubmissionDeadline { get; set; }
        public List<PhotoDto> Photos { get; set; } = new();
    }
}
