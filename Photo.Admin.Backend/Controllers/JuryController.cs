using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Controllers
{
    /// <summary>Independent jury evaluation — each jury sees only Selected photos and only their own scores.</summary>
    [Route("api/jury")]
    [Authorize(Roles = UserRoles.Jury)]
    public class JuryController : BaseApiController
    {
        private readonly IJuryService _jury;

        public JuryController(IJuryService jury)
        {
            _jury = jury;
        }

        [HttpGet("progress")]
        public async Task<IActionResult> Progress(CancellationToken ct)
            => Success("Progress retrieved", await _jury.GetProgressAsync(CurrentUserId, ct));

        [HttpGet("photos")]
        public async Task<IActionResult> Photos([FromQuery] JuryPhotoFilterRequest filter, CancellationToken ct)
            => Success("Photos retrieved", await _jury.GetPhotosAsync(CurrentUserId, filter, ct));

        /// <param name="photoId">The photograph's entry code, e.g. WP-27-7K4Q9 (the PhotoId returned by the list).</param>
        [HttpGet("photos/{photoId}")]
        public async Task<IActionResult> Photo(string photoId, CancellationToken ct)
            => Success("Photo retrieved", await _jury.GetPhotoAsync(CurrentUserId, photoId, ct));

        /// <summary>Save or update a score. Allowed any time before final submission.</summary>
        [HttpPut("photos/{photoId}/score")]
        public async Task<IActionResult> SaveScore(string photoId, [FromBody] SaveScoreRequest request, CancellationToken ct)
            => Success("Score saved", await _jury.SaveScoreAsync(CurrentUserId, photoId, request, ct));

        /// <summary>Final submission — locks all of this jury's scores permanently.</summary>
        [HttpPost("submit-final")]
        public async Task<IActionResult> SubmitFinal(CancellationToken ct)
            => Success("Final evaluation submitted", await _jury.SubmitFinalAsync(CurrentUserId, ct));
    }
}
