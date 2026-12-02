using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Photo.Admin.Backend.Models
{
    /// <summary>
    /// One jury member's score for one photo. Unique per (PhotoId, JuryNumber).
    /// Stored in the "jury_scores" collection.
    /// </summary>
    public class JuryScore
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

        [BsonRepresentation(BsonType.ObjectId)]
        public string PhotoId { get; set; } = string.Empty;

        [BsonRepresentation(BsonType.ObjectId)]
        public string JuryUserId { get; set; } = string.Empty;

        public int JuryNumber { get; set; }

        // Denormalised so scores can be filtered by theme without a join
        public PhotoTheme Theme { get; set; }

        [BsonRepresentation(BsonType.Decimal128)]
        public decimal Score { get; set; }

        public string? Comments { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
