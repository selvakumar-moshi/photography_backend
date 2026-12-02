using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Controllers
{
    [Route("api/profile")]
    [Authorize]
    public class ProfileController : BaseApiController
    {
        private readonly IUserProfileService _profile;

        public ProfileController(IUserProfileService profile)
        {
            _profile = profile;
        }

        /// <summary>View own profile (any role).</summary>
        [HttpGet]
        public async Task<IActionResult> Get(CancellationToken ct)
            => Success("Profile retrieved", await _profile.GetProfileAsync(CurrentUserId, ct));

        /// <summary>Edit own profile. Participants can only edit while the submission period is open.</summary>
        [HttpPut]
        public async Task<IActionResult> Update([FromBody] UpdateProfileRequest request, CancellationToken ct)
            => Success("Profile updated", await _profile.UpdateProfileAsync(CurrentUserId, request, ct));

        /// <summary>Participant dashboard: profile, photos, upload allowance, submission window.</summary>
        [HttpGet("dashboard")]
        [Authorize(Roles = UserRoles.User)]
        public async Task<IActionResult> Dashboard(CancellationToken ct)
            => Success("Dashboard retrieved", await _profile.GetDashboardAsync(CurrentUserId, ct));
    }
}
