using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using PhoneNumbers;
using Photo.Admin.Backend.Models;
using Photo.Admin.Backend.Services;

namespace Photo.Admin.Backend.DTOs
{
    /// <summary>Permitted values and limits of the contestant registration form (mirrored in the React app).</summary>
    public static class RegistrationRules
    {
        public static readonly string[] Salutations = { "Mr.", "Ms.", "Dr.", "Prof." };

        /// <summary>Genders the registration form offers (enum names as sent in JSON).</summary>
        public static readonly string[] Genders = { nameof(Gender.Male), nameof(Gender.Female), nameof(Gender.NonBinary) };

        public static readonly string[] PhotographicHonours =
            { "AFIP", "EFIP", "FFIP", "AFIAP", "EFIAP", "EFIAP-B", "EFIAP-S", "EFIAP-G" };

        public const int MaxPhotographicHonours = 3;

        public const int NameMaxLength = 30;
        public const int PhotographyClubMaxLength = 50;
        public const int AddressMaxLength = 100;
        public const int CityMaxLength = 50;
        public const int StateMaxLength = 50;
        public const int ZipcodeMaxLength = 12;
        public const int EmailMaxLength = 254;
        public const int PasswordMinLength = 8;
        public const int PasswordMaxLength = 15;

        /// <summary>Letters/digits with optional inner spaces or hyphens, 3–12 characters (covers national formats such as 600001, SW1A 1AA, 12345-6789).</summary>
        public const string Zipcode = @"^[A-Za-z0-9](?:[A-Za-z0-9 \-]{1,10})[A-Za-z0-9]$";

        /// <summary>Practical email format: local@domain.tld, no spaces, single @.</summary>
        public const string Email = @"^[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+@[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?)+$";

        public const string EmailExistsMessage = "Email address already exists. Please try another email address.";
        public const string PasswordMismatchMessage = "Password do not match.";
        public const string TermsMessage = "You must accept the Terms and Conditions.";
    }

    /// <summary>Value must be one of the listed options (exact match). Null/empty is left to [Required].</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class OneOfAttribute : ValidationAttribute
    {
        private readonly string[] _options;

        public OneOfAttribute(params string[] options) => _options = options;

        protected override ValidationResult? IsValid(object? value, ValidationContext context)
        {
            if (value is not string s || string.IsNullOrWhiteSpace(s)) return ValidationResult.Success;
            return _options.Contains(s.Trim(), StringComparer.Ordinal)
                ? ValidationResult.Success
                : new ValidationResult(ErrorMessage ?? $"Select a valid {context.DisplayName}.", new[] { context.MemberName! });
        }
    }

    /// <summary>
    /// Optional: none, or up to three distinct honours from the permitted list.
    /// A missing/null list is the same as none.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class PhotographicHonoursAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext context)
        {
            var member = new[] { context.MemberName! };
            var items = (value as IEnumerable<string?>)?.ToList() ?? new List<string?>();

            if (items.Count == 0)
                return ValidationResult.Success;
            if (items.Any(string.IsNullOrWhiteSpace) || items.Any(i => !RegistrationRules.PhotographicHonours.Contains(i!.Trim(), StringComparer.Ordinal)))
                return new ValidationResult("Select photographic honours only from the list provided.", member);
            if (items.Select(i => i!.Trim()).Distinct(StringComparer.Ordinal).Count() != items.Count)
                return new ValidationResult("Each photographic honour can be selected only once.", member);
            if (items.Count > RegistrationRules.MaxPhotographicHonours)
                return new ValidationResult($"Select not more than {RegistrationRules.MaxPhotographicHonours} photographic honours.", member);

            return ValidationResult.Success;
        }
    }

    /// <summary>
    /// Date of birth must not be in the future and the contestant must have completed the configured
    /// minimum age on the server-side registration date.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class EligibleDateOfBirthAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext context)
        {
            if (value is not DateOnly dob) return ValidationResult.Success; // [Required] handles missing

            var options = (context.GetService(typeof(IOptions<RegistrationOptions>)) as IOptions<RegistrationOptions>)?.Value
                          ?? new RegistrationOptions();
            var clock = context.GetService(typeof(TimeProvider)) as TimeProvider;
            var today = RegistrationCalendar.Today(options, clock);
            var member = new[] { context.MemberName! };

            if (dob > today)
                return new ValidationResult("Date of birth cannot be a future date.", member);
            if (dob < today.AddYears(-120))
                return new ValidationResult("Enter a valid date of birth.", member);
            if (dob > RegistrationCalendar.LatestEligibleBirthDate(today, options.MinimumAge))
                return new ValidationResult(
                    $"You must have completed {options.MinimumAge} years of age on the date of registration " +
                    $"(born on or before {RegistrationCalendar.LatestEligibleBirthDate(today, options.MinimumAge):dd MMM yyyy}).", member);

            return ValidationResult.Success;
        }
    }

    /// <summary>Country name must be one of the ISO 3166-1 countries in <see cref="Countries"/>.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class KnownCountryAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext context)
        {
            if (value is not string s || string.IsNullOrWhiteSpace(s)) return ValidationResult.Success;
            return Countries.CodeOf(s) != null
                ? ValidationResult.Success
                : new ValidationResult("Select a country from the list.", new[] { context.MemberName! });
        }
    }

    /// <summary>
    /// International mobile number check (libphonenumber): the number must be a valid mobile number
    /// for the selected calling-code region, and the calling code must belong to that region.
    /// Reads IsdCode and MobileCountryCode from the containing <see cref="RegisterRequest"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class InternationalMobileAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext context)
        {
            if (value is not string number || string.IsNullOrWhiteSpace(number)) return ValidationResult.Success;
            if (context.ObjectInstance is not RegisterRequest req) return ValidationResult.Success;

            var member = new[] { context.MemberName! };
            var result = MobileNumberParser.TryParse(req.MobileCountryCode, req.IsdCode, number, out _, out var error);
            return result ? ValidationResult.Success : new ValidationResult(error, member);
        }
    }

    public static class MobileNumberParser
    {
        private static readonly PhoneNumberUtil Util = PhoneNumberUtil.GetInstance();

        /// <summary>Calling code ("+91") for an ISO region, or null if libphonenumber does not know it.</summary>
        public static string? CallingCodeOf(string? region)
        {
            if (string.IsNullOrWhiteSpace(region)) return null;
            var code = Util.GetCountryCodeForRegion(region.Trim().ToUpperInvariant());
            return code == 0 ? null : $"+{code}";
        }

        public static bool TryParse(string? region, string? isdCode, string number, out PhoneNumber? parsed, out string error)
        {
            parsed = null;
            region = region?.Trim().ToUpperInvariant();
            var expectedIsd = CallingCodeOf(region);
            if (expectedIsd == null)
            {
                error = "Select a valid country calling code.";
                return false;
            }
            if (!string.Equals(expectedIsd, isdCode?.Trim(), StringComparison.Ordinal))
            {
                error = "The country calling code does not match the selected country.";
                return false;
            }

            var digits = number.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(digits, @"^\d{4,17}$"))
            {
                error = "Enter the mobile number using digits only, without the country code.";
                return false;
            }

            try
            {
                var p = Util.Parse(digits, region);
                var type = Util.GetNumberType(p);
                if (!Util.IsValidNumberForRegion(p, region) ||
                    (type != PhoneNumberType.MOBILE && type != PhoneNumberType.FIXED_LINE_OR_MOBILE))
                {
                    error = $"Enter a valid mobile number for {expectedIsd}.";
                    return false;
                }
                parsed = p;
                error = string.Empty;
                return true;
            }
            catch (NumberParseException)
            {
                error = $"Enter a valid mobile number for {expectedIsd}.";
                return false;
            }
        }

        public static string NationalNumber(PhoneNumber p) => Util.GetNationalSignificantNumber(p);
        public static string E164(PhoneNumber p) => Util.Format(p, PhoneNumberFormat.E164);
    }

    /// <summary>8–15 characters with at least one upper-case letter, one digit and one special character.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class RegistrationPasswordAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext context)
        {
            if (value is not string pwd || pwd.Length == 0) return ValidationResult.Success;

            var problems = new List<string>();
            if (pwd.Length < RegistrationRules.PasswordMinLength || pwd.Length > RegistrationRules.PasswordMaxLength)
                problems.Add($"be {RegistrationRules.PasswordMinLength}–{RegistrationRules.PasswordMaxLength} characters long");
            if (!pwd.Any(c => c is >= 'A' and <= 'Z'))
                problems.Add("contain at least one uppercase letter (A–Z)");
            if (!pwd.Any(char.IsAsciiDigit))
                problems.Add("contain at least one number (0–9)");
            if (!pwd.Any(c => !char.IsAsciiLetterOrDigit(c) && !char.IsWhiteSpace(c)))
                problems.Add("contain at least one special character (e.g. ! @ # $ %)");

            return problems.Count == 0
                ? ValidationResult.Success
                : new ValidationResult($"Password must {string.Join(", ", problems)}.", new[] { context.MemberName! });
        }
    }
}
