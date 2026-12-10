using System.Globalization;
using System.Text;
using MongoDB.Driver;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Admin view of jury scores, combined rankings, CSV export and result publishing.
    /// Blind judging: photographs are identified by entry code only, and titles/photographer details are added
    /// only once every jury has made its final submission (<see cref="IContestSettingsService.AreIdentitiesRevealedAsync"/>).
    /// </summary>
    public class EvaluationService : IEvaluationService
    {
        private readonly MongoDbContext _db;
        private readonly IJudgingImageService _judging;
        private readonly IContestSettingsService _settings;
        private readonly ILogger<EvaluationService> _logger;

        public EvaluationService(MongoDbContext db, IJudgingImageService judging, IContestSettingsService settings, ILogger<EvaluationService> logger)
        {
            _db = db;
            _judging = judging;
            _settings = settings;
            _logger = logger;
        }

        public async Task<PagedResult<JuryScoreDetailDto>> GetScoresAsync(ScoreQueryRequest query, CancellationToken ct = default)
        {
            var f = Builders<JuryScore>.Filter;
            var filter = f.Empty;
            if (query.Theme.HasValue) filter &= f.Eq(s => s.Theme, query.Theme.Value);
            if (query.JuryNumber.HasValue) filter &= f.Eq(s => s.JuryNumber, query.JuryNumber.Value);

            var (skip, take) = Guard.Paging(query);
            var total = await _db.JuryScores.CountDocumentsAsync(filter, cancellationToken: ct);
            var scores = await _db.JuryScores.Find(filter)
                .SortBy(s => s.Theme).ThenBy(s => s.PhotoId).ThenBy(s => s.JuryNumber)
                .Skip(skip).Limit(take).ToListAsync(ct);

            var photoIds = scores.Select(s => s.PhotoId).Distinct().ToList();
            var photos = (await _db.Photos.Find(p => photoIds.Contains(p.Id)).ToListAsync(ct)).ToDictionary(p => p.Id);
            var juries = await JuriesByNumberAsync(ct);
            var revealed = await _settings.AreIdentitiesRevealedAsync(await _settings.GetAsync(ct), ct);

            return new PagedResult<JuryScoreDetailDto>
            {
                Items = scores.Select(s =>
                {
                    juries.TryGetValue(s.JuryNumber, out var jury);
                    return new JuryScoreDetailDto
                    {
                        ScoreId = s.Id,
                        PhotoId = s.PhotoId,
                        EntryCode = photos.GetValueOrDefault(s.PhotoId)?.EntryCode,
                        PhotoTitle = revealed ? photos.GetValueOrDefault(s.PhotoId)?.Title : null,
                        Theme = s.Theme,
                        JuryNumber = s.JuryNumber,
                        JuryName = jury?.FullName ?? $"Jury {s.JuryNumber}",
                        Score = s.Score,
                        Comments = s.Comments,
                        IsFinal = jury?.JuryFinalSubmittedAt != null,
                        CreatedAt = s.CreatedAt,
                        UpdatedAt = s.UpdatedAt
                    };
                }).ToList(),
                Page = query.Page,
                PageSize = take,
                TotalCount = total
            };
        }

        public async Task<List<PhotoScoreSummaryDto>> GetRankingsAsync(PhotoTheme? theme, CancellationToken ct = default)
        {
            var settings = await _settings.GetAsync(ct);
            var revealed = await _settings.AreIdentitiesRevealedAsync(settings, ct);

            var pf = Builders<ContestPhoto>.Filter;
            var photoFilter = pf.Eq(p => p.Status, PhotoStatus.Selected);
            if (theme.HasValue) photoFilter &= pf.Eq(p => p.Theme, theme.Value);
            var photos = await _db.Photos.Find(photoFilter).ToListAsync(ct);

            var photoIds = photos.Select(p => p.Id).ToList();
            var scores = (await _db.JuryScores.Find(s => photoIds.Contains(s.PhotoId)).ToListAsync(ct))
                .GroupBy(s => s.PhotoId)
                .ToDictionary(g => g.Key, g => g.ToDictionary(s => s.JuryNumber, s => s.Score));

            var owners = new Dictionary<string, User>();
            if (revealed)
            {
                var ownerIds = photos.Select(p => p.UserId).Distinct().ToList();
                owners = (await _db.Users.Find(u => ownerIds.Contains(u.Id)).ToListAsync(ct)).ToDictionary(u => u.Id);
            }

            var rows = photos.Select(p =>
            {
                var s = scores.GetValueOrDefault(p.Id) ?? new Dictionary<int, decimal>();
                owners.TryGetValue(p.UserId, out var owner);
                var total = s.Values.Sum();
                return new PhotoScoreSummaryDto
                {
                    PhotoId = p.Id,
                    EntryCode = p.EntryCode,
                    Theme = p.Theme,
                    ImageUrl = _judging.GetUrl(p),
                    IdentityRevealed = revealed,
                    Title = revealed ? p.Title : null,
                    UserId = revealed ? p.UserId : null,
                    ContestantNumber = owner?.ContestantNumber,
                    PhotographerName = revealed ? owner?.FullName ?? string.Empty : null,
                    PhotographerEmail = revealed ? owner?.Email ?? string.Empty : null,
                    Country = revealed ? p.Country : null,
                    Jury1Score = s.TryGetValue(1, out var j1) ? j1 : null,
                    Jury2Score = s.TryGetValue(2, out var j2) ? j2 : null,
                    Jury3Score = s.TryGetValue(3, out var j3) ? j3 : null,
                    JuryCountScored = s.Count,
                    TotalScore = total,
                    AverageScore = s.Count == 0 ? 0 : Math.Round(total / s.Count, 2)
                };
            }).ToList();

            // Rank within each theme: highest total first; equal totals share a rank (1, 2, 2, 4).
            var ranked = new List<PhotoScoreSummaryDto>();
            foreach (var group in rows.GroupBy(r => r.Theme).OrderBy(g => g.Key))
            {
                var ordered = group.OrderByDescending(r => r.TotalScore).ThenByDescending(r => r.JuryCountScored).ThenBy(r => r.EntryCode).ToList();
                for (var i = 0; i < ordered.Count; i++)
                {
                    ordered[i].Rank = i > 0 && ordered[i].TotalScore == ordered[i - 1].TotalScore ? ordered[i - 1].Rank : i + 1;
                    ordered[i].IsWinner = ordered[i].JuryCountScored > 0 && ordered[i].Rank <= settings.WinnersPerTheme;
                }
                ranked.AddRange(ordered);
            }
            return ranked;
        }

        public async Task<List<JuryStatusDto>> GetJuryStatusAsync(CancellationToken ct = default)
        {
            var juries = await JuriesByNumberAsync(ct);
            var totalSelected = await _db.Photos.CountDocumentsAsync(p => p.Status == PhotoStatus.Selected, cancellationToken: ct);

            var result = new List<JuryStatusDto>();
            for (var n = JuryPanel.MinJuryNumber; n <= JuryPanel.MaxJuryNumber; n++)
            {
                var number = n;
                juries.TryGetValue(number, out var jury);
                result.Add(new JuryStatusDto
                {
                    JuryNumber = number,
                    Assigned = jury != null,
                    JuryUserId = jury?.Id,
                    JuryName = jury?.FullName,
                    Email = jury?.Email,
                    TotalToScore = totalSelected,
                    ScoredCount = await _db.JuryScores.CountDocumentsAsync(s => s.JuryNumber == number, cancellationToken: ct),
                    IsFinalSubmitted = jury?.JuryFinalSubmittedAt != null,
                    FinalSubmittedAt = jury?.JuryFinalSubmittedAt
                });
            }
            return result;
        }

        public async Task<byte[]> ExportRankingsCsvAsync(PhotoTheme? theme, CancellationToken ct = default)
        {
            var rows = await GetRankingsAsync(theme, ct);
            var sb = new StringBuilder();
            // Photographer columns stay empty until every jury has submitted (blind judging).
            sb.AppendLine("Theme,Rank,Winner,EntryCode,ContestantNumber,Title,Photographer,Email,Country,Jury1,Jury2,Jury3,JuriesScored,Total,Average");

            foreach (var r in rows)
            {
                sb.AppendJoin(',',
                    Csv(r.Theme.ToString()), r.Rank, r.IsWinner ? "Yes" : "No", Csv(r.EntryCode), Csv(r.ContestantNumber), Csv(r.Title),
                    Csv(r.PhotographerName), Csv(r.PhotographerEmail), Csv(r.Country),
                    Num(r.Jury1Score), Num(r.Jury2Score), Num(r.Jury3Score), r.JuryCountScored,
                    Num(r.TotalScore), Num(r.AverageScore));
                sb.AppendLine();
            }

            // UTF-8 BOM so Excel opens non-ASCII names correctly
            return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        }

        public async Task<ContestSettingsDto> PublishResultsAsync(string adminId, CancellationToken ct = default)
        {
            var settings = await _settings.GetAsync(ct);
            if (!settings.JuryEvaluationOpen)
                throw new ConflictException("Jury evaluation has not been opened yet.");
            if (settings.ResultsPublished)
                throw new ConflictException("Results are already published.");

            var status = await GetJuryStatusAsync(ct);
            var pending = status.Where(s => !s.IsFinalSubmitted).Select(s => s.JuryNumber).ToList();
            if (pending.Count > 0)
                throw new ConflictException($"Cannot publish: final evaluation not yet submitted by Jury {string.Join(", ", pending)}.");

            await SetPublishedAsync(true, adminId, ct);
            _logger.LogInformation("Admin {AdminId} published results", adminId);
            return _settings.ToDto(await _settings.GetAsync(ct));
        }

        public async Task<ContestSettingsDto> UnpublishResultsAsync(string adminId, CancellationToken ct = default)
        {
            await SetPublishedAsync(false, adminId, ct);
            _logger.LogInformation("Admin {AdminId} unpublished results", adminId);
            return _settings.ToDto(await _settings.GetAsync(ct));
        }

        public async Task<List<PublishedResultDto>> GetPublishedResultsAsync(CancellationToken ct = default)
        {
            var settings = await _settings.GetAsync(ct);
            if (!settings.ResultsPublished)
                throw new NotFoundException("Results have not been published yet.");

            var rankings = await GetRankingsAsync(null, ct);
            return rankings.Where(r => r.IsWinner).Select(r => new PublishedResultDto
            {
                Theme = r.Theme,
                Rank = r.Rank,
                EntryCode = r.EntryCode,
                PhotoTitle = r.Title ?? string.Empty,
                PhotographerName = r.PhotographerName ?? string.Empty,
                Country = r.Country ?? string.Empty,
                ImageUrl = r.ImageUrl,
                TotalScore = r.TotalScore,
                AverageScore = r.AverageScore
            }).ToList();
        }

        // ───────────────────────── helpers ─────────────────────────

        private Task SetPublishedAsync(bool published, string adminId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            return _db.ContestSettings.UpdateOneAsync(x => x.Id == ContestSettings.DefaultId, Builders<ContestSettings>.Update
                .Set(x => x.ResultsPublished, published)
                .Set(x => x.ResultsPublishedAt, published ? now : null)
                .Set(x => x.UpdatedAt, now)
                .Set(x => x.UpdatedBy, adminId), cancellationToken: ct);
        }

        /// <summary>Active jury account per jury number.</summary>
        private async Task<Dictionary<int, User>> JuriesByNumberAsync(CancellationToken ct)
        {
            var juries = await _db.Users.Find(u => u.Role == UserRoles.Jury && u.IsActive && u.JuryNumber != null).ToListAsync(ct);
            return juries.GroupBy(j => j.JuryNumber!.Value).ToDictionary(g => g.Key, g => g.First());
        }

        private static string Num(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty;

        /// <summary>Quotes a CSV field and neutralises spreadsheet formula injection (=, +, -, @ prefixes).</summary>
        private static string Csv(string? value)
        {
            value ??= string.Empty;
            if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
