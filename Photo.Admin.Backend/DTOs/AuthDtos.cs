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

    /// <summary>
    /// Contestant registration ("Create your Photographer Profile").
    /// Every rule here is also enforced by the React form; this is the authoritative check.
    /// Rules and permitted values live in <see cref="RegistrationRules"/>.
    /// </summary>
    public class RegisterRequest
    {
        // ── Group 1: Name and other details ──
        [Required(ErrorMessage = "Select a salutation.")]
        [OneOf("Mr.", "Ms.", "Dr.", "Prof.", ErrorMessage = "Select a valid salutation.")]
        public string Salutation { get; set => field = Trim(value); } = string.Empty;

        [Required(ErrorMessage = "Enter your first name.")]
        [StringLength(RegistrationRules.NameMaxLength, ErrorMessage = "First name cannot exceed 30 characters.")]
        public string FirstName { get; set => field = Trim(value); } = string.Empty;

        [StringLength(RegistrationRules.NameMaxLength, ErrorMessage = "Middle name cannot exceed 30 characters.")]
        public string? MiddleName { get; set => field = TrimToNull(value); }

        [Required(ErrorMessage = "Enter your last name (surname).")]
        [StringLength(RegistrationRules.NameMaxLength, ErrorMessage = "Last name cannot exceed 30 characters.")]
        public string LastName { get; set => field = Trim(value); } = string.Empty;

        /// <summary>Male, Female or NonBinary. A string (not the enum) so an unknown value gives a field error instead of failing the whole body.</summary>
        [Required(ErrorMessage = "Select your gender.")]
        [OneOf(nameof(Models.Gender.Male), nameof(Models.Gender.Female), nameof(Models.Gender.NonBinary), ErrorMessage = "Select a valid gender.")]
        public string Gender { get; set => field = Trim(value); } = string.Empty;

        /// <summary>yyyy-MM-dd.</summary>
        [Required(ErrorMessage = "Select your date of birth.")]
        [EligibleDateOfBirth]
        public DateOnly? DateOfBirth { get; set; }

        [PhotographicHonours]
        public List<string>? PhotographicHonours { get; set; }

        [StringLength(RegistrationRules.PhotographyClubMaxLength, ErrorMessage = "Photography club cannot exceed 50 characters.")]
        public string? PhotographyClub { get; set => field = TrimToNull(value); }

        // ── Group 2: Address ──
        [Required(ErrorMessage = "Enter your address.")]
        [StringLength(RegistrationRules.AddressMaxLength, ErrorMessage = "Address cannot exceed 100 characters.")]
        public string Address { get; set => field = Trim(value); } = string.Empty;

        [Required(ErrorMessage = "Enter your city / town / village.")]
        [StringLength(RegistrationRules.CityMaxLength, ErrorMessage = "City / Town / Village cannot exceed 50 characters.")]
        public string City { get; set => field = Trim(value); } = string.Empty;

        [Required(ErrorMessage = "Enter your state / province.")]
        [StringLength(RegistrationRules.StateMaxLength, ErrorMessage = "State / Province cannot exceed 50 characters.")]
        public string State { get; set => field = Trim(value); } = string.Empty;

        [Required(ErrorMessage = "Enter your zipcode.")]
        [StringLength(RegistrationRules.ZipcodeMaxLength, ErrorMessage = "Zipcode cannot exceed 12 characters.")]
        [RegularExpression(RegistrationRules.Zipcode, ErrorMessage = "Enter a valid zipcode (letters, digits, spaces or hyphens).")]
        public string Zipcode { get; set => field = Trim(value); } = string.Empty;

        /// <summary>Country name exactly as in the country list (stored as before).</summary>
        [Required(ErrorMessage = "Select your country.")]
        [StringLength(100)]
        [KnownCountry]
        public string Country { get; set => field = Trim(value); } = string.Empty;

        // ── Group 3: Contact information ──
        [Required(ErrorMessage = "Enter your email address.")]
        [StringLength(RegistrationRules.EmailMaxLength, ErrorMessage = "Email cannot exceed 254 characters.")]
        [RegularExpression(RegistrationRules.Email, ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set => field = Trim(value); } = string.Empty;

        /// <summary>ISO 3166-1 alpha-2 region the calling code was picked for (needed because several countries share +1, +7, +44 …).</summary>
        [Required(ErrorMessage = "Select the country calling code.")]
        [StringLength(2, MinimumLength = 2, ErrorMessage = "Select the country calling code.")]
        public string MobileCountryCode { get; set => field = Trim(value); } = string.Empty;

        [Required(ErrorMessage = "Select the country calling code.")]
        [RegularExpression(ValidationPatterns.IsdCode, ErrorMessage = "Calling code must look like +91.")]
        public string IsdCode { get; set => field = Trim(value); } = string.Empty;

        [Required(ErrorMessage = "Enter your mobile number.")]
        [InternationalMobile]
        public string MobileNumber { get; set => field = Trim(value); } = string.Empty;

        // ── Group 4: Create password ──
        [Required(ErrorMessage = "Enter a password.")]
        [RegistrationPassword]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirm your password.")]
        [StringLength(RegistrationRules.PasswordMaxLength, ErrorMessage = "Confirm password cannot exceed 15 characters.")]
        [Compare(nameof(Password), ErrorMessage = RegistrationRules.PasswordMismatchMessage)]
        public string ConfirmPassword { get; set; } = string.Empty;

        // ── Rules, Terms and Conditions ──
        [Range(typeof(bool), "true", "true", ErrorMessage = RegistrationRules.TermsMessage)]
        public bool AcceptTerms { get; set; }

        private static string Trim(string? value) => value?.Trim() ?? string.Empty;
        private static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public class EmailAvailabilityRequest
    {
        [Required(ErrorMessage = "Enter your email address.")]
        [StringLength(RegistrationRules.EmailMaxLength)]
        [RegularExpression(RegistrationRules.Email, ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set => field = value?.Trim() ?? string.Empty; } = string.Empty;
    }

    public class EmailAvailabilityResponse
    {
        public bool Available { get; set; }
        public string? Message { get; set; }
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
