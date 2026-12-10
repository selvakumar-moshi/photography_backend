using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Photo.Admin.Backend.Models
{
    /// <summary>
    /// Participant, Admin or Jury account. Stored in the "users" collection.
    /// </summary>
    public class User
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

        // Personal information
        /// <summary>Display name. For registrations it is "First Middle Last", kept so existing screens keep working.</summary>
        public string FullName { get; set; } = string.Empty;
        public string? Salutation { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }

        /// <summary>Calendar date (stored as UTC midnight).</summary>
        [BsonDateTimeOptions(DateOnly = true)]
        public DateTime? DateOfBirth { get; set; }

        /// <summary>Age in completed years. For registrations it is calculated from DateOfBirth on the registration date.</summary>
        public int? Age { get; set; }
        public Gender? Gender { get; set; }
        public List<string>? PhotographicHonours { get; set; }
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? Country { get; set; }      // canonical country-list name
        public string? CountryCode { get; set; }  // ISO 3166-1 alpha-2
        public string? State { get; set; }
        public string? Pincode { get; set; }      // "Zipcode" on the registration form
        public string? PhotographyClub { get; set; }

        // Contact information
        public string? IsdCode { get; set; }            // e.g. "+91"
        public string? MobileCountryCode { get; set; }  // ISO region the calling code was chosen for, e.g. "IN"
        public string? MobileNumber { get; set; }       // national significant number, digits only
        public string? MobileNumberE164 { get; set; }   // e.g. "+919876543210"
        public string Email { get; set; } = string.Empty; // always stored lower-case

        // Account
        public string PasswordHash { get; set; } = string.Empty;

        /// <summary>
        /// Increased whenever the password is changed or reset. Every JWT carries the value it was issued with
        /// ("sv" claim), and a token whose value no longer matches is rejected, so all earlier sessions end.
        /// Missing on older documents, which reads as 0.
        /// </summary>
        public int SessionVersion { get; set; }
        public string Role { get; set; } = UserRoles.User;
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Contestants only: registration number such as "DJMPC27-00255", assigned at registration from an atomic counter
        /// (older accounts get one from the startup backfill). Unique (sparse index). Never shown next to photographs
        /// while judging is blind.
        /// </summary>
        [BsonIgnoreIfNull]
        public string? ContestantNumber { get; set; }

        // Consent
        public bool AcceptedTerms { get; set; }
        public DateTime? TermsAcceptedAt { get; set; }     // server time (UTC)
        public string? TermsAcceptedEdition { get; set; }  // e.g. "DJMPC 2027"

        // Jury-only
        public int? JuryNumber { get; set; }
        public DateTime? JuryFinalSubmittedAt { get; set; }

        // Password reset (only a SHA-256 hash of the token is stored)
        public string? PasswordResetTokenHash { get; set; }
        public DateTime? PasswordResetExpiresAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
    }
}
