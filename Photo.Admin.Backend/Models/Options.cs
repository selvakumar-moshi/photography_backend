namespace Photo.Admin.Backend.Models
{
    /// <summary>Bound from the "PhotoUpload" configuration section.</summary>
    public class PhotoUploadOptions
    {
        public int MaxPhotosPerUser { get; set; } = 12;
        /// <summary>Uploads smaller than this are rejected (1 MB = 1,048,576 bytes).</summary>
        public int MinFileSizeMB { get; set; } = 1;

        /// <summary>Uploads larger than this are rejected.</summary>
        public int MaxFileSizeMB { get; set; } = 5;
        /// <summary>S3 folder inside the bucket. Objects are stored as {KeyPrefix}/{userId}/{guid}.{ext}.</summary>
        public string KeyPrefix { get; set; } = "photography";

        /// <summary>
        /// Folder for the metadata-free judging copies shown to Admin and Jury. Objects are stored as
        /// {JudgingKeyPrefix}/{EntryCode}-{random}.jpg, so the path carries no contestant id.
        /// </summary>
        public string JudgingKeyPrefix { get; set; } = "judging";

        /// <summary>When true (recommended) images are served via short-lived pre-signed URLs, so the bucket can stay private.</summary>
        public bool UsePresignedUrls { get; set; } = true;
        public int PresignedUrlExpiryMinutes { get; set; } = 60;

        public long MinFileSizeBytes => MinFileSizeMB * 1024L * 1024L;
        public long MaxFileSizeBytes => MaxFileSizeMB * 1024L * 1024L;
    }

    /// <summary>
    /// Bound from the "Admin" section. If Email and Password are set and no account with that email exists,
    /// an Admin account is created at startup. Supply these via user-secrets / environment variables,
    /// never in a committed appsettings file.
    /// </summary>
    public class BootstrapAdminOptions
    {
        public string? Email { get; set; }
        public string? Password { get; set; }
        public string FullName { get; set; } = "Administrator";
    }

    /// <summary>
    /// Bound from the "Registration" section. Rules for the contestant registration form;
    /// the server's own clock (in <see cref="TimeZoneId"/>) is the authoritative registration date.
    /// </summary>
    public class RegistrationOptions
    {
        /// <summary>Contest edition recorded against the Terms and Conditions acceptance.</summary>
        public string ContestEdition { get; set; } = "DJMPC 2027";

        /// <summary>Contestants must have completed this many years on the registration date.</summary>
        public int MinimumAge { get; set; } = 18;

        /// <summary>IANA or Windows time zone id used to decide "today" for age eligibility.</summary>
        public string TimeZoneId { get; set; } = "Asia/Kolkata";

        // No registration opening/closing dates by design: the Admin team enables and disables the
        // registration link on the DJMPC website manually.
    }

    /// <summary>Bound from the "App" configuration section.</summary>
    public class AppOptions
    {
        /// <summary>Frontend page that accepts ?token=... for password reset.</summary>
        public string PasswordResetUrl { get; set; } = "http://localhost:5173/reset-password";
        public int PasswordResetTokenMinutes { get; set; } = 30;
    }
}
