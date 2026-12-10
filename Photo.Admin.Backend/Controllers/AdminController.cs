using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Controllers
{
    /// <summary>Admin: users, photo management, selection process and contest settings.</summary>
    [Route("api/admin")]
    [Authorize(Roles = UserRoles.Admin)]
    public class AdminController : BaseApiController
    {
        private readonly IAdminService _admin;
        private readonly IContestSettingsService _settings;

        public AdminController(IAdminService admin, IContestSettingsService settings)
        {
            _admin = admin;
            _settings = settings;
        }

        // ── Dashboard ──

        /// <summary>Total submissions / selected / rejected and theme-wise statistics.</summary>
        [HttpGet("dashboard")]
        public async Task<IActionResult> Dashboard(CancellationToken ct)
            => Success("Dashboard retrieved", await _admin.GetDashboardAsync(ct));

        // ── Users ──

        [HttpGet("users")]
        public async Task<IActionResult> GetUsers([FromQuery] UserFilterRequest filter, CancellationToken ct)
            => Success("Users retrieved", await _admin.GetUsersAsync(filter, ct));

        [HttpGet("users/{id}")]
        public async Task<IActionResult> GetUser(string id, CancellationToken ct)
            => Success("User retrieved", await _admin.GetUserDetailAsync(id, ct));

        [HttpPatch("users/{id}/active")]
        public async Task<IActionResult> SetUserActive(string id, [FromBody] SetUserActiveRequest request, CancellationToken ct)
        {
            await _admin.SetUserActiveAsync(CurrentUserId, id, request.IsActive!.Value, ct);
            return Success(request.IsActive.Value ? "User activated" : "User deactivated");
        }

        /// <summary>Create an Admin or Jury (1-3) account.</summary>
        [HttpPost("staff")]
        public async Task<IActionResult> CreateStaff([FromBody] CreateStaffRequest request, CancellationToken ct)
            => Success("Account created", await _admin.CreateStaffAsync(request, ct), 201);

        // ── Photos ──

        /// <summary>Search and filter all photographs (theme, status, text search, user, country, award).</summary>
        [HttpGet("photos")]
        public async Task<IActionResult> GetPhotos([FromQuery] PhotoFilterRequest filter, CancellationToken ct)
            => Success("Photos retrieved", await _admin.GetPhotosAsync(filter, ct));

        [HttpGet("photos/{id}")]
        public async Task<IActionResult> GetPhoto(string id, CancellationToken ct)
            => Success("Photo retrieved", await _admin.GetPhotoAsync(id, ct));

        /// <summary>Mark a photo Selected / Rejected (or back to Pending).</summary>
        [HttpPut("photos/{id}/review")]
        public async Task<IActionResult> Review(string id, [FromBody] ReviewPhotoRequest request, CancellationToken ct)
            => Success("Photo reviewed", await _admin.ReviewPhotoAsync(CurrentUserId, id, request, ct));

        [HttpPut("photos/review")]
        public async Task<IActionResult> BulkReview([FromBody] BulkReviewRequest request, CancellationToken ct)
            => Success("Photos reviewed", await _admin.BulkReviewAsync(CurrentUserId, request, ct));

        /// <summary>Mark all remaining Pending photos (optionally of one theme) as Rejected.</summary>
        [HttpPost("photos/finalize-selection")]
        public async Task<IActionResult> FinalizeSelection([FromQuery] PhotoTheme? theme, CancellationToken ct)
            => Success("Selection finalized", await _admin.FinalizeSelectionAsync(CurrentUserId, theme, ct));

        /// <summary>
        /// Permanently delete one unwanted / inappropriate photograph (record, jury scores and image files).
        /// The contestant's registration and other photographs are not touched. Admin only (class-level [Authorize]).
        /// </summary>
        [HttpDelete("photos/{id}")]
        public async Task<IActionResult> DeletePhoto(string id, CancellationToken ct)
            => Success("Photograph deleted", await _admin.DeletePhotoAsync(CurrentUserId, id, ct));

        // ── Contest settings / workflow ──

        [HttpGet("settings")]
        public async Task<IActionResult> GetSettings(CancellationToken ct)
            => Success("Settings retrieved", _settings.ToDto(await _settings.GetAsync(ct)));

        [HttpPut("settings")]
        public async Task<IActionResult> UpdateSettings([FromBody] UpdateContestSettingsRequest request, CancellationToken ct)
            => Success("Settings updated", await _settings.UpdateAsync(request, CurrentUserId, ct));

        /// <summary>Closes submissions, auto-rejects Pending photos and moves Selected photos to jury evaluation.</summary>
        [HttpPost("open-jury-evaluation")]
        public async Task<IActionResult> OpenJuryEvaluation(CancellationToken ct)
            => Success("Jury evaluation opened", await _admin.OpenJuryEvaluationAsync(CurrentUserId, ct));
    }
}
