using System.ComponentModel.DataAnnotations;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.DTOs
{
    public static class PhotoRules
    {
        public const int TitleMaxLength = 80;
        public const string TitleLengthMessage = "Title must be 2 to 80 characters.";
        public const int LocationMaxLength = 80;
        public const string LocationLengthMessage = "Location must be 80 characters or fewer.";
        public const int CameraModelMaxLength = 100;
        public const string CameraModelLengthMessage = "Camera model must be 100 characters or fewer.";
    }

    /// <summary>multipart/form-data body for uploading a new photo.</summary>
    public class PhotoUploadRequest
    {
        [Required(ErrorMessage = "Please choose a photograph to upload.")]
        public IFormFile? Image { get; set; }

        [Required(ErrorMessage = "Select a theme for the photograph."), EnumDataType(typeof(PhotoTheme), ErrorMessage = "Select a valid theme.")]
        public PhotoTheme? Theme { get; set; }

        [Required(ErrorMessage = "Title is required."), StringLength(PhotoRules.TitleMaxLength, MinimumLength = 2, ErrorMessage = PhotoRules.TitleLengthMessage)]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required."), StringLength(2000, MinimumLength = 5, ErrorMessage = "Description must be 5 to 2,000 characters.")]
        public string Description { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string Country { get; set; } = string.Empty;

        [Required(ErrorMessage = "Location is required."), StringLength(PhotoRules.LocationMaxLength, ErrorMessage = PhotoRules.LocationLengthMessage)]
        public string Location { get; set; } = string.Empty;

        [Required(ErrorMessage = "Camera model is required."), StringLength(PhotoRules.CameraModelMaxLength, ErrorMessage = PhotoRules.CameraModelLengthMessage)]
        public string CameraModel { get; set; } = string.Empty;

        /// <summary>Has this image received any National or International Award?</summary>
        [Required]
        public bool? HasAward { get; set; }

        [StringLength(500)]
        public string? AwardDetails { get; set; }
    }

    /// <summary>multipart/form-data body for updating a photo. Image is optional — omit it to keep the current file.</summary>
    public class PhotoUpdateRequest
    {
        public IFormFile? Image { get; set; }

        [Required(ErrorMessage = "Select a theme for the photograph."), EnumDataType(typeof(PhotoTheme), ErrorMessage = "Select a valid theme.")]
        public PhotoTheme? Theme { get; set; }

        [Required(ErrorMessage = "Title is required."), StringLength(PhotoRules.TitleMaxLength, MinimumLength = 2, ErrorMessage = PhotoRules.TitleLengthMessage)]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required."), StringLength(2000, MinimumLength = 5, ErrorMessage = "Description must be 5 to 2,000 characters.")]
        public string Description { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string Country { get; set; } = string.Empty;

        [Required(ErrorMessage = "Location is required."), StringLength(PhotoRules.LocationMaxLength, ErrorMessage = PhotoRules.LocationLengthMessage)]
        public string Location { get; set; } = string.Empty;

        /// <summary>Optional on update: omit it (or send it empty) to keep the photograph's current camera model.</summary>
        [StringLength(PhotoRules.CameraModelMaxLength, ErrorMessage = PhotoRules.CameraModelLengthMessage)]
        public string? CameraModel { get; set; }

        [Required]
        public bool? HasAward { get; set; }

        [StringLength(500)]
        public string? AwardDetails { get; set; }
    }

    /// <summary>Photo as seen by its owner.</summary>
    public class PhotoDto
    {
        public string Id { get; set; } = string.Empty;

        /// <summary>The photograph's blind-judging code, e.g. "WP-27-7K4Q9".</summary>
        public string? EntryCode { get; set; }
        public PhotoTheme Theme { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string? CameraModel { get; set; }
        public bool HasAward { get; set; }
        public string? AwardDetails { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public string OriginalFileName { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }

        /// <summary>False once the admin has reviewed the photo or the submission period has closed.</summary>
        public bool IsEditable { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
