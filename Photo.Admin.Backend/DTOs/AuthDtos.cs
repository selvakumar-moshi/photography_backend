using System.ComponentModel.DataAnnotations;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.DTOs
{
    internal static class ValidationPatterns
    {
        // 8-64 chars, at least one letter and one digit
        public const string Password = @"^(?=.*[A-Za-z])(?=.*\d).{8,64}$";
        public const string PasswordMessage = "Password must be 8-64 characters and contain at least one letter and one digit.";
        public const string IsdCode = @"^\+\d{1,4}$";
        public const string Mobile = @"^\d{6,15}$";
        public const string Pincode = @"^[A-Za-z0-9 \-]{3,10}$";
    }

    public class LoginRequest
    {
        [Required, EmailAddress, StringLength(254)]
        public string Email { get; set; } = string.Empty;

        [Required, StringLength(64)]
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterRequest
    {
        // Personal information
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

        // Contact information
        [Required, RegularExpression(ValidationPatterns.IsdCode, ErrorMessage = "ISD code must look like +91.")]
        public string IsdCode { get; set; } = string.Empty;

        [Required, RegularExpression(ValidationPatterns.Mobile, ErrorMessage = "Mobile number must be 6-15 digits.")]
        public string MobileNumber { get; set; } = string.Empty;

        [Required, EmailAddress, StringLength(254)]
        public string Email { get; set; } = string.Empty;

        // Account
        [Required, RegularExpression(ValidationPatterns.Password, ErrorMessage = ValidationPatterns.PasswordMessage)]
        public string Password { get; set; } = string.Empty;

        [Required, Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        // Consent
        [Range(typeof(bool), "true", "true", ErrorMessage = "You must accept the Terms and Conditions.")]
        public bool AcceptTerms { get; set; }
    }

    public class ForgotPasswordRequest
    {
        [Required, EmailAddress, StringLength(254)]
        public string Email { get; set; } = string.Empty;
    }

    public class ResetPasswordRequest
    {
        [Required, StringLength(200)]
        public string Token { get; set; } = string.Empty;

        [Required, RegularExpression(ValidationPatterns.Password, ErrorMessage = ValidationPatterns.PasswordMessage)]
        public string NewPassword { get; set; } = string.Empty;

        [Required, Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }

    public class ChangePasswordRequest
    {
        [Required, StringLength(64)]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required, RegularExpression(ValidationPatterns.Password, ErrorMessage = ValidationPatterns.PasswordMessage)]
        public string NewPassword { get; set; } = string.Empty;

        [Required, Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }

    public class AuthResponse
    {
        public string Token { get; set; } = string.Empty;
        public int ExpiresInMinutes { get; set; }
        public UserProfileDto User { get; set; } = new();

        /// <summary>True for participants who have not uploaded their first photo yet — the frontend should route to the upload page instead of the dashboard.</summary>
        public bool RequiresInitialPhotoUpload { get; set; }
    }
}
