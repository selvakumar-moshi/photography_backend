using MongoDB.Driver;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    public class ContestSettingsService : IContestSettingsService
    {
        private readonly MongoDbContext _db;

        public ContestSettingsService(MongoDbContext db)
        {
            _db = db;
        }

        public async Task<ContestSettings> GetAsync(CancellationToken ct = default)
        {
            var settings = await _db.ContestSettings.Find(x => x.Id == ContestSettings.DefaultId).FirstOrDefaultAsync(ct);
            if (settings != null) return settings;

            settings = new ContestSettings();
            await _db.ContestSettings.ReplaceOneAsync(x => x.Id == settings.Id, settings, new ReplaceOptions { IsUpsert = true }, ct);
            return settings;
        }

        public async Task EnsureSubmissionOpenAsync(CancellationToken ct = default)
        {
            var settings = await GetAsync(ct);
            if (!settings.IsSubmissionWindowOpen(DateTime.UtcNow))
                throw new ForbiddenException("The submission period is closed. Profiles and photographs can no longer be changed.");
        }

        public async Task<ContestSettingsDto> UpdateAsync(UpdateContestSettingsRequest request, string adminId, CancellationToken ct = default)
        {
            var limits = new Dictionary<string, int>();
            if (request.SelectionLimits != null)
            {
                foreach (var (key, value) in request.SelectionLimits)
                {
                    if (!Enum.TryParse<PhotoTheme>(key, ignoreCase: true, out var theme))
                        throw new ValidationException($"Unknown theme '{key}'. Use Nature, Wildlife or AerialView.");
                    if (value < 0)
                        throw new ValidationException("Selection limits cannot be negative.");
                    limits[theme.ToString()] = value;
                }
            }

            var settings = await GetAsync(ct);
            if (settings.JuryEvaluationOpen && request.MaxScore != settings.MaxScore)
            {
                var anyScores = await _db.JuryScores.Find(FilterDefinition<JuryScore>.Empty).AnyAsync(ct);
                if (anyScores)
                    throw new ConflictException("MaxScore cannot be changed after juries have started scoring.");
            }

            settings.SubmissionOpen = request.SubmissionOpen!.Value;
            settings.SubmissionDeadline = request.SubmissionDeadline?.ToUniversalTime();
            settings.MaxScore = request.MaxScore;
            settings.WinnersPerTheme = request.WinnersPerTheme;
            settings.SelectionLimits = limits;
            settings.UpdatedAt = DateTime.UtcNow;
            settings.UpdatedBy = adminId;

            await _db.ContestSettings.ReplaceOneAsync(x => x.Id == settings.Id, settings, new ReplaceOptions { IsUpsert = true }, ct);
            return ToDto(settings);
        }

        public async Task<bool> AreIdentitiesRevealedAsync(ContestSettings settings, CancellationToken ct = default)
        {
            if (settings.ResultsPublished) return true;
            if (!settings.JuryEvaluationOpen) return false;

            var submitted = await _db.Users
                .Find(u => u.Role == UserRoles.Jury && u.IsActive && u.JuryNumber != null && u.JuryFinalSubmittedAt != null)
                .Project(u => u.JuryNumber)
                .ToListAsync(ct);

            for (var n = JuryPanel.MinJuryNumber; n <= JuryPanel.MaxJuryNumber; n++)
                if (!submitted.Contains(n)) return false;
            return true;
        }

        public ContestSettingsDto ToDto(ContestSettings s) => new()
        {
            SubmissionOpen = s.SubmissionOpen,
            SubmissionWindowOpenNow = s.IsSubmissionWindowOpen(DateTime.UtcNow),
            SubmissionDeadline = s.SubmissionDeadline,
            JuryEvaluationOpen = s.JuryEvaluationOpen,
            JuryEvaluationOpenedAt = s.JuryEvaluationOpenedAt,
            ResultsPublished = s.ResultsPublished,
            ResultsPublishedAt = s.ResultsPublishedAt,
            MaxScore = s.MaxScore,
            WinnersPerTheme = s.WinnersPerTheme,
            SelectionLimits = new Dictionary<string, int>(s.SelectionLimits)
        };
    }
}
