using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.DTOs
{
    public class JuryScoreDetailDto
    {
        public string ScoreId { get; set; } = string.Empty;
        public string PhotoId { get; set; } = string.Empty;
        public string? EntryCode { get; set; }

        /// <summary>Null while judging is blind.</summary>
        public string? PhotoTitle { get; set; }
        public PhotoTheme Theme { get; set; }
        public int JuryNumber { get; set; }
        public string JuryName { get; set; } = string.Empty;
        public decimal Score { get; set; }
        public string? Comments { get; set; }

        /// <summary>True once that jury member has made their final submission.</summary>
        public bool IsFinal { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class ScoreQueryRequest : PagedQuery
    {
        public PhotoTheme? Theme { get; set; }
        public int? JuryNumber { get; set; }
    }

    /// <summary>Combined score row for one Selected photo.</summary>
    public class PhotoScoreSummaryDto
    {
        public int Rank { get; set; }
        public string PhotoId { get; set; } = string.Empty;
        public string? EntryCode { get; set; }
        public PhotoTheme Theme { get; set; }

        /// <summary>Judging copy (metadata removed).</summary>
        public string ImageUrl { get; set; } = string.Empty;

        /// <summary>False until every jury has made its final submission; the fields below are null until then.</summary>
        public bool IdentityRevealed { get; set; }
        public string? Title { get; set; }
        public string? UserId { get; set; }
        public string? ContestantNumber { get; set; }
        public string? PhotographerName { get; set; }
        public string? PhotographerEmail { get; set; }
        public string? Country { get; set; }
        public decimal? Jury1Score { get; set; }
        public decimal? Jury2Score { get; set; }
        public decimal? Jury3Score { get; set; }
        public int JuryCountScored { get; set; }
        public decimal TotalScore { get; set; }
        public decimal AverageScore { get; set; }
        public bool IsWinner { get; set; }
    }

    public class JuryStatusDto
    {
        public int JuryNumber { get; set; }
        public string? JuryUserId { get; set; }
        public string? JuryName { get; set; }
        public string? Email { get; set; }
        public bool Assigned { get; set; }
        public long ScoredCount { get; set; }
        public long TotalToScore { get; set; }
        public bool IsFinalSubmitted { get; set; }
        public DateTime? FinalSubmittedAt { get; set; }
    }

    /// <summary>Public result row — intentionally excludes email and other contact details.</summary>
    public class PublishedResultDto
    {
        public PhotoTheme Theme { get; set; }
        public int Rank { get; set; }
        public string? EntryCode { get; set; }
        public string PhotoTitle { get; set; } = string.Empty;
        public string PhotographerName { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
        public decimal TotalScore { get; set; }
        public decimal AverageScore { get; set; }
    }
}
