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

        /// <summary>Camera used for the photograph (max 100 characters). Null on photographs uploaded before this field existed.</summary>
        public string? CameraModel { get; set; }
        public bool HasAward { get; set; }
        public string? AwardDetails { get; set; }

        /// <summary>
        /// Blind-judging identifier, e.g. "WP-27-7K4Q9" (theme, edition year, random). The only name Admin and Jury
        /// see until all juries have submitted. Unique (sparse index); null only for records awaiting the startup backfill.
        /// </summary>
        [BsonIgnoreIfNull]
        public string? EntryCode { get; set; }

        /// <summary>Storage key of the metadata-free judging copy shown to Admin and Jury. Null until created.</summary>
        [BsonIgnoreIfNull]
        public string? JudgingKey { get; set; }

        // S3 object (the contestant's original upload, metadata intact; never shown to the panel while judging is blind)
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
