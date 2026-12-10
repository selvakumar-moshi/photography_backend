using MongoDB.Bson.Serialization.Attributes;

namespace Photo.Admin.Backend.Models
{
    /// <summary>
    /// Atomic sequence (one document per sequence) in the "counters" collection,
    /// e.g. { _id: "contestant:DJMPC27", seq: 255 } for contestant numbers.
    /// </summary>
    public class Counter
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        public long Seq { get; set; }
    }
}
