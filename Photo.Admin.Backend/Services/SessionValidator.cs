using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Ends sessions server-side. A JWT is accepted only while its "sv" claim equals the account's current
    /// <see cref="Models.User.SessionVersion"/>; changing or resetting the password increases that value,
    /// so every token issued earlier gets 401 on its next request. Tokens issued before this check existed
    /// carry no claim and count as version 0, which is what accounts start with.
    /// </summary>
    public static class SessionValidator
    {
        public const string SessionEndedMessage = "Your session has ended. Please log in again.";

        public static async Task ValidateAsync(TokenValidatedContext context)
        {
            var principal = context.Principal;
            var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId) || !ObjectId.TryParse(userId, out _))
            {
                context.Fail(SessionEndedMessage);
                return;
            }

            var claim = principal!.FindFirstValue(JwtService.SessionVersionClaim);
            var tokenVersion = int.TryParse(claim, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;

            // Read just the one field as a raw document: accounts saved before this field existed simply
            // don't have it, and must count as version 0 (not as a missing account).
            var db = context.HttpContext.RequestServices.GetRequiredService<MongoDbContext>();
            var doc = await db.Users.Find(x => x.Id == userId)
                .Project<BsonDocument>(Builders<Models.User>.Projection.Include(x => x.SessionVersion))
                .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

            if (doc is null) // account no longer exists (e.g. a deleted contestant)
            {
                context.Fail(SessionEndedMessage);
                return;
            }

            var current = doc.TryGetValue(SessionVersionElement.Value, out var value) && value.IsNumeric ? value.ToInt32() : 0;
            if (current != tokenVersion)
                context.Fail(SessionEndedMessage);
        }

        // Stored element name of User.SessionVersion ("sessionVersion" under the camelCase convention).
        private static readonly Lazy<string> SessionVersionElement = new(() =>
            BsonClassMap.LookupClassMap(typeof(Models.User)).GetMemberMap(nameof(Models.User.SessionVersion)).ElementName);
    }
}
