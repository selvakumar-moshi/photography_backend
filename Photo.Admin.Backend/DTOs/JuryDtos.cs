using System.ComponentModel.DataAnnotations;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.DTOs
{
    /// <summary>
    /// What a jury member sees: photo details and ONLY their own score.
    /// Photographer identity and other juries' scores are deliberately excluded.
    /// </summary>
    public class JuryPhotoDto
    {
        public string PhotoId { get; set; } = string.Empty;
        public PhotoTheme Theme { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public bool HasAward { get; set; }
        public string? AwardDetails { get; set; }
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
