using System.ComponentModel.DataAnnotations;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.DTOs
{
    /// <summary>
    /// What a jury member sees: the image, its entry code and ONLY their own score (blind judging).
    /// Photographer identity, the contestant's title/description/location/award text, upload times and other
    /// juries' scores are deliberately excluded. The internal database id is not exposed either: PhotoId is the
    /// entry code, and the jury endpoints take it in place of an id.
    /// </summary>
    public class JuryPhotoDto
    {
        /// <summary>Same value as <see cref="EntryCode"/>; use it in /api/jury/photos/{photoId} routes.</summary>
        public string PhotoId { get; set; } = string.Empty;
        public string EntryCode { get; set; } = string.Empty;
        public PhotoTheme Theme { get; set; }

        /// <summary>Judging copy (metadata removed).</summary>
        public string ImageUrl { get; set; } = string.Empty;

        public decimal? MyScore { get; set; }
        public string? MyComments { get; set; }
        public DateTime? ScoredAt { get; set; }
    }

    public class JuryPhotoFilterRequest : PagedQuery
    {
        public PhotoTheme? Theme { get; set; }

        /// <summary>true = only photos I have scored, false = only unscored, null = all.</summary>
        public bool? Scored { get; set; }
    }

    public class SaveScoreRequest
    {
        [Required, Range(0, 1000)]
        public decimal? Score { get; set; }

        [StringLength(1000)]
        public string? Comments { get; set; }
    }

    public class JuryProgressDto
    {
        public int JuryNumber { get; set; }
        public long TotalPhotos { get; set; }
        public long ScoredPhotos { get; set; }
        public long Remaining => Math.Max(0, TotalPhotos - ScoredPhotos);
        public decimal MaxScore { get; set; }
        public bool EvaluationOpen { get; set; }
        public bool IsFinalSubmitted { get; set; }
        public DateTime? FinalSubmittedAt { get; set; }
        public List<ThemeProgressDto> Themes { get; set; } = new();
    }

    public class ThemeProgressDto
    {
        public PhotoTheme Theme { get; set; }
        public long TotalPhotos { get; set; }
        public long ScoredPhotos { get; set; }
    }
}
