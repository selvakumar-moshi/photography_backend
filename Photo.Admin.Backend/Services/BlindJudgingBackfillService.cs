using MongoDB.Driver;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Runs once in the background at startup and brings records created before blind judging up to date:
    /// contestant numbers (in registration order), photo entry codes, and metadata-free judging copies.
    /// Safe to run on every start: it only touches records that are still missing a value, and each update is
    /// conditional, so it never overwrites a value set meanwhile by a live request.
    /// Until a photograph has its judging copy, Admin and Jury see a placeholder instead of the image,
    /// and jury evaluation cannot be opened (see AdminService.OpenJuryEvaluationAsync).
    /// </summary>
    public class BlindJudgingBackfillService : BackgroundService
    {
        private readonly MongoDbContext _db;
        private readonly IStorageService _storage;
        private readonly IEntryCodeService _codes;
        private readonly IJudgingImageService _judging;
        private readonly ILogger<BlindJudgingBackfillService> _logger;

        public BlindJudgingBackfillService(MongoDbContext db, IStorageService storage, IEntryCodeService codes,
            IJudgingImageService judging, ILogger<BlindJudgingBackfillService> logger)
        {
            _db = db;
            _storage = storage;
            _codes = codes;
            _judging = judging;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            try
            {
                var numbers = await AssignContestantNumbersAsync(ct);
                var codes = await AssignEntryCodesAsync(ct);
                var (copies, failed) = await CreateJudgingCopiesAsync(ct);

                if (numbers + codes + copies + failed > 0)
                    _logger.LogInformation(
                        "Blind-judging backfill: {Numbers} contestant numbers, {Codes} entry codes, {Copies} judging copies created, {Failed} failed",
                        numbers, codes, copies, failed);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // shutting down
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Blind-judging backfill failed; it will run again on the next start");
            }
        }

        private async Task<int> AssignContestantNumbersAsync(CancellationToken ct)
        {
            var ids = await _db.Users.Find(u => u.Role == UserRoles.User && u.ContestantNumber == null)
                .SortBy(u => u.CreatedAt).Project(u => u.Id).ToListAsync(ct);

            var assigned = 0;
            foreach (var id in ids)
            {
                var number = await _codes.NextContestantNumberAsync(ct);
                var result = await _db.Users.UpdateOneAsync(u => u.Id == id && u.ContestantNumber == null,
                    Builders<User>.Update.Set(u => u.ContestantNumber, number), cancellationToken: ct);
                assigned += (int)result.ModifiedCount;
            }
            return assigned;
        }

        private async Task<int> AssignEntryCodesAsync(CancellationToken ct)
        {
            var photos = await _db.Photos.Find(p => p.EntryCode == null)
                .Project(p => new { p.Id, p.Theme }).ToListAsync(ct);

            var assigned = 0;
            foreach (var photo in photos)
            {
                for (var attempt = 0; attempt < 3; attempt++)
                {
                    var code = await _codes.NewEntryCodeAsync(photo.Theme, ct);
                    try
                    {
                        var result = await _db.Photos.UpdateOneAsync(p => p.Id == photo.Id && p.EntryCode == null,
                            Builders<ContestPhoto>.Update.Set(p => p.EntryCode, code), cancellationToken: ct);
                        assigned += (int)result.ModifiedCount;
                        break;
                    }
                    catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
                    {
                        // Another photograph took this code a moment ago; draw again.
                    }
                }
            }
            return assigned;
        }

        private async Task<(int Created, int Failed)> CreateJudgingCopiesAsync(CancellationToken ct)
        {
            var photos = await _db.Photos.Find(p => p.JudgingKey == null && p.EntryCode != null)
                .Project(p => new { p.Id, p.S3Key, p.EntryCode }).ToListAsync(ct);

            int created = 0, failed = 0;
            foreach (var photo in photos)
            {
                string? key = null;
                try
                {
                    var original = await _storage.ReadAsync(photo.S3Key, ct);
                    key = await _judging.CreateAsync(original, photo.EntryCode!, ct);

                    // Only attach the copy if the record still points at the same original and code.
                    var result = await _db.Photos.UpdateOneAsync(
                        p => p.Id == photo.Id && p.JudgingKey == null && p.S3Key == photo.S3Key && p.EntryCode == photo.EntryCode,
                        Builders<ContestPhoto>.Update.Set(p => p.JudgingKey, key), cancellationToken: ct);

                    if (result.ModifiedCount == 1) created++;
                    else await _storage.DeleteAsync(key, CancellationToken.None);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    failed++;
                    if (key != null) await _storage.DeleteAsync(key, CancellationToken.None);
                    _logger.LogWarning(ex, "Could not create the judging copy for photo {PhotoId}", photo.Id);
                }
            }
            return (created, failed);
        }
    }
}
