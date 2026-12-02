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
        public string FullName { get; set; } = string.Empty;
        public int? Age { get; set; }
        public Gender? Gender { get; set; }
        public string? Address { get; set; }
        public string? Country { get; set; }
        public string? State { get; set; }
        public string? Pincode { get; set; }
        public string? PhotographyClub { get; set; }

        // Contact information
        public string? IsdCode { get; set; }
        public string? MobileNumber { get; set; }
        public string Email { get; set; } = string.Empty; // always stored lower-case

        // Account
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = UserRoles.User;
        public bool IsActive { get; set; } = true;

        // Consent
        public bool AcceptedTerms { get; set; }
        public DateTime? TermsAcceptedAt { get; set; }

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
