using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <inheritdoc cref="IEntryCodeService"/>
    public class EntryCodeService : IEntryCodeService
    {
        private const int MaxAttempts = 20;

        private readonly MongoDbContext _db;
        private readonly RegistrationOptions _registration;

        public EntryCodeService(MongoDbContext db, IOptions<RegistrationOptions> registration)
        {
            _db = db;
            _registration = registration.Value;
        }

        public async Task<string> NextContestantNumberAsync(CancellationToken ct = default)
        {
            var edition = _registration.ContestEdition;
            var counterId = EntryCodeFormat.ContestantCounterId(edition);

            // $inc on an upserted document is atomic, so two registrations can never receive the same number.
            var counter = await _db.Counters.FindOneAndUpdateAsync(
                Builders<Counter>.Filter.Eq(c => c.Id, counterId),
                Builders<Counter>.Update.Inc(c => c.Seq, 1),
                new FindOneAndUpdateOptions<Counter> { IsUpsert = true, ReturnDocument = ReturnDocument.After },
                ct);

            return EntryCodeFormat.ContestantNumber(edition, counter.Seq);
        }

        public async Task<string> NewEntryCodeAsync(PhotoTheme theme, CancellationToken ct = default)
        {
            // ~28.6 million codes per theme and edition, so a clash is rare; the unique index on entryCode
            // is the final guarantee if two uploads pick the same free code at the same moment.
            for (var attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var code = EntryCodeFormat.NewEntryCode(theme, _registration.ContestEdition);
                if (!await _db.Photos.Find(p => p.EntryCode == code).AnyAsync(ct))
                    return code;
            }
            throw new InvalidOperationException("Could not allocate a unique photo entry code.");
        }
    }
}
