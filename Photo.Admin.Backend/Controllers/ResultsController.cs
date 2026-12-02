using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Photo.Admin.Backend.Interface;

namespace Photo.Admin.Backend.Controllers
{
    /// <summary>Public winners list, available only after the admin publishes results.</summary>
    [Route("api/results")]
    [AllowAnonymous]
    public class ResultsController : BaseApiController
    {
        private readonly IEvaluationService _evaluation;

        public ResultsController(IEvaluationService evaluation)
        {
            _evaluation = evaluation;
        }

        [HttpGet]
        public async Task<IActionResult> Get(CancellationToken ct)
            => Success("Results retrieved", await _evaluation.GetPublishedResultsAsync(ct));
    }
}
