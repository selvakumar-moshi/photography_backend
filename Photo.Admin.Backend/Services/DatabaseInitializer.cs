using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Runs once at startup: creates indexes, ensures the contest settings document exists
    /// and (optionally) seeds the first Admin account from BootstrapAdmin configuration.
    /// </summary>
    public class DatabaseInitializer : IHostedService
    {
        private readonly MongoDbContext _db;
        private readonly BootstrapAdminOptions _bootstrap;
        private readonly ILogger<DatabaseInitializer> _logger;

        public DatabaseInitializer(MongoDbContext db, IOptions<BootstrapAdminOptions> bootstrap, ILogger<DatabaseInitializer> logger)
        {
            _db = db;
            _bootstrap = bootstrap.Value;
            _logger = logger;
        }

        public async Task StartAsync(CancellationToken ct)
        {
            try
            {
                await CreateIndexesAsync(ct);
                await EnsureSettingsAsync(ct);
                await SeedAdminAsync(ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "MongoDB initialization failed");
            }
        }

        public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

        private async Task CreateIndexesAsync(CancellationToken ct)
        {
            var u = Builders<User>.IndexKeys;
            await _db.Users.Indexes.CreateManyAsync(new[]
            {
                new CreateIndexModel<User>(u.Ascending(x => x.Email), new CreateIndexOptions { Unique = true }),
                new CreateIndexModel<User>(u.Ascending(x => x.Role)),
                new CreateIndexModel<User>(u.Ascending(x => x.PasswordResetTokenHash), new CreateIndexOptions { Sparse = true }),
                // Sparse: staff accounts (and contestants awaiting the backfill) have no contestant number.
                new CreateIndexModel<User>(u.Ascending(x => x.ContestantNumber), new CreateIndexOptions { Unique = true, Sparse = true })
            }, ct);

            var p = Builders<ContestPhoto>.IndexKeys;
            await _db.Photos.Indexes.CreateManyAsync(new[]
            {
                // Guarantees every photograph's blind-judging code is unique.
                new CreateIndexModel<ContestPhoto>(p.Ascending(x => x.EntryCode), new CreateIndexOptions { Unique = true, Sparse = true }),
                new CreateIndexModel<ContestPhoto>(p.Ascending(x => x.UserId)),
                new CreateIndexModel<ContestPhoto>(p.Ascending(x => x.Theme).Ascending(x => x.Status)),
                new CreateIndexModel<ContestPhoto>(p.Descending(x => x.CreatedAt))
            }, ct);

            var s = Builders<JuryScore>.IndexKeys;
            await _db.JuryScores.Indexes.CreateManyAsync(new[]
            {
                new CreateIndexModel<JuryScore>(s.Ascending(x => x.PhotoId).Ascending(x => x.JuryNumber), new CreateIndexOptions { Unique = true }),
                new CreateIndexModel<JuryScore>(s.Ascending(x => x.JuryNumber).Ascending(x => x.Theme))
            }, ct);

            _logger.LogInformation("MongoDB indexes ensured");
        }

        private async Task EnsureSettingsAsync(CancellationToken ct)
        {
            var exists = await _db.ContestSettings.Find(x => x.Id == ContestSettings.DefaultId).AnyAsync(ct);
            if (!exists)
                await _db.ContestSettings.InsertOneAsync(new ContestSettings(), cancellationToken: ct);
        }

        private async Task SeedAdminAsync(CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(_bootstrap.Email) || string.IsNullOrWhiteSpace(_bootstrap.Password))
                return;

            // Created once; if the account already exists it is left untouched,
            // so a password changed later via change-password is not reverted on restart.
            var email = _bootstrap.Email.Trim().ToLowerInvariant();
            var existing = await _db.Users.Find(x => x.Email == email).FirstOrDefaultAsync(ct);
            if (existing != null)
            {
                if (existing.Role != UserRoles.Admin)
                    _logger.LogWarning("Configured Admin email already belongs to a non-admin account; skipping admin seed");
                return;
            }

            await _db.Users.InsertOneAsync(new User
            {
                FullName = _bootstrap.FullName,
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(_bootstrap.Password),
                Role = UserRoles.Admin,
                AcceptedTerms = true,
                TermsAcceptedAt = DateTime.UtcNow
            }, cancellationToken: ct);

            _logger.LogWarning("Admin account {Email} created from configuration.", email);
        }
    }
}
