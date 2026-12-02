using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Photo.Admin.Backend.Models
{
    /// <summary>
    /// A contest submission. Stored in the "photos" collection; the image itself lives in S3.
    /// </summary>
    public class ContestPhoto
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

        [BsonRepresentation(BsonType.ObjectId)]
        public string UserId { get; set; } = string.Empty;

        public PhotoTheme Theme { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public bool HasAward { get; set; }
        public string? AwardDetails { get; set; }

        // S3 object
        public string S3Key { get; set; } = string.Empty;
        public string OriginalFileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }

        // Admin review
        public PhotoStatus Status { get; set; } = PhotoStatus.Pending;

        [BsonRepresentation(BsonType.ObjectId)]
        public string? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewNotes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
