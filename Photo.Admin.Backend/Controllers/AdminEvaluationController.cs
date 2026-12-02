using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Controllers
{
    /// <summary>Admin access to jury scores, rankings, export and result publishing.</summary>
    [Route("api/admin/evaluation")]
    [Authorize(Roles = UserRoles.Admin)]
    public class AdminEvaluationController : BaseApiController
    {
        private readonly IEvaluationService _evaluation;

        public AdminEvaluationController(IEvaluationService evaluation)
        {
            _evaluation = evaluation;
        }

        /// <summary>Each jury's progress and final-submission status.</summary>
        [HttpGet("juries")]
        public async Task<IActionResult> JuryStatus(CancellationToken ct)
            => Success("Jury status retrieved", await _evaluation.GetJuryStatusAsync(ct));

        /// <summary>Individual score records from all juries (filter by theme and/or juryNumber).</summary>
        [HttpGet("scores")]
        public async Task<IActionResult> Scores([FromQuery] ScoreQueryRequest query, CancellationToken ct)
            => Success("Scores retrieved", await _evaluation.GetScoresAsync(query, ct));

        /// <summary>Combined scores (Jury 1/2/3, total, average) with theme-wise ranking.</summary>
        [HttpGet("rankings")]
        public async Task<IActionResult> Rankings([FromQuery] PhotoTheme? theme, CancellationToken ct)
            => Success("Rankings retrieved", await _evaluation.GetRankingsAsync(theme, ct));

        /// <summary>Download the ranking report as CSV.</summary>
        [HttpGet("export")]
        public async Task<IActionResult> Export([FromQuery] PhotoTheme? theme, CancellationToken ct)
        {
            var bytes = await _evaluation.ExportRankingsCsvAsync(theme, ct);
            var name = $"evaluation-report-{(theme?.ToString() ?? "all").ToLowerInvariant()}-{DateTime.UtcNow:yyyyMMdd-HHmm}.csv";
            return File(bytes, "text/csv", name);
        }

        /// <summary>Publish results (requires all three juries to have final-submitted).</summary>
        [HttpPost("publish")]
        public async Task<IActionResult> Publish(CancellationToken ct)
            => Success("Results published", await _evaluation.PublishResultsAsync(CurrentUserId, ct));

        [HttpPost("unpublish")]
        public async Task<IActionResult> Unpublish(CancellationToken ct)
            => Success("Results unpublished", await _evaluation.UnpublishResultsAsync(CurrentUserId, ct));
    }
}
