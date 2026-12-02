using System.ComponentModel.DataAnnotations;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.DTOs
{
    /// <summary>multipart/form-data body for uploading a new photo.</summary>
    public class PhotoUploadRequest
    {
        [Required]
        public IFormFile? Image { get; set; }

        [Required]
        public PhotoTheme? Theme { get; set; }

        [Required, StringLength(150, MinimumLength = 2)]
        public string Title { get; set; } = string.Empty;

        [Required, StringLength(2000, MinimumLength = 5)]
        public string Description { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string Country { get; set; } = string.Empty;

        [Required, StringLength(200)]
        public string Location { get; set; } = string.Empty;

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

        [Required]
        public PhotoTheme? Theme { get; set; }

        [Required, StringLength(150, MinimumLength = 2)]
        public string Title { get; set; } = string.Empty;

        [Required, StringLength(2000, MinimumLength = 5)]
        public string Description { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string Country { get; set; } = string.Empty;

        [Required, StringLength(200)]
        public string Location { get; set; } = string.Empty;

        [Required]
        public bool? HasAward { get; set; }

        [StringLength(500)]
        public string? AwardDetails { get; set; }
    }

    /// <summary>Photo as seen by its owner.</summary>
    public class PhotoDto
    {
        public string Id { get; set; } = string.Empty;
        public PhotoTheme Theme { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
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
