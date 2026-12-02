using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Photo.Admin.Backend.Models
{
    /// <summary>
    /// Single document (Id = "default") that controls the contest workflow phases.
    /// Stored in the "contest_settings" collection.
    /// </summary>
    public class ContestSettings
    {
        public const string DefaultId = "default";

        [BsonId]
        public string Id { get; set; } = DefaultId;

        /// <summary>Users may register photos / edit profile while this is true and the deadline has not passed.</summary>
        public bool SubmissionOpen { get; set; } = true;
        public DateTime? SubmissionDeadline { get; set; }

        /// <summary>Once true, admin selection is locked and juries can score Selected photos.</summary>
        public bool JuryEvaluationOpen { get; set; }
        public DateTime? JuryEvaluationOpenedAt { get; set; }

        public bool ResultsPublished { get; set; }
        public DateTime? ResultsPublishedAt { get; set; }

        [BsonRepresentation(BsonType.Decimal128)]
        public decimal MaxScore { get; set; } = 10m;

        public int WinnersPerTheme { get; set; } = 3;

        /// <summary>Optional max number of Selected photos per theme (key = theme name, e.g. "Nature").</summary>
        public Dictionary<string, int> SelectionLimits { get; set; } = new();

        public DateTime? UpdatedAt { get; set; }

        [BsonRepresentation(BsonType.ObjectId)]
        public string? UpdatedBy { get; set; }

        public bool IsSubmissionWindowOpen(DateTime utcNow) =>
            SubmissionOpen && !JuryEvaluationOpen && (SubmissionDeadline == null || utcNow <= SubmissionDeadline.Value);
    }
}
