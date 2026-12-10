using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Photo.Admin.Backend.DTOs;
using Photo.Admin.Backend.Interface;

namespace Photo.Admin.Backend.Controllers
{
    /// <summary>Login, registration and password management for all roles.</summary>
    [Route("api/auth")]
    [EnableRateLimiting("auth")]
    public class AuthController : BaseApiController
    {
        private readonly IAuthService _auth;

        public AuthController(IAuthService auth)
        {
            _auth = auth;
        }

        /// <summary>Login (Go). Returns a JWT and whether the initial photo upload is still required.</summary>
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
            => Success("Login successful", await _auth.LoginAsync(request, ct));

        /// <summary>Participant registration. Returns a JWT so the user can go straight to the mandatory first upload.</summary>
        [HttpPost("register")]
        [AllowAnonymous]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
            => Success("Registration successful. Please upload your first photograph.", await _auth.RegisterAsync(request, ct), 201);

        /// <summary>
        /// Registration form helper: is this email still free? (trimmed, case-insensitive).
        /// POST so the address is not written to URLs or access logs. Has its own, looser rate limit
        /// because the form calls it as the user types; uniqueness is still enforced by register.
        /// </summary>
        [HttpPost("email-availability")]
        [AllowAnonymous]
        [EnableRateLimiting("email-check")]
        public async Task<IActionResult> EmailAvailability([FromBody] EmailAvailabilityRequest request, CancellationToken ct)
        {
            var result = await _auth.CheckEmailAvailabilityAsync(request, ct);
            return Success(result.Available ? "Email address is available." : result.Message!, result);
        }

        [HttpPost("forgot-password")]
        [AllowAnonymous]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
        {
            await _auth.ForgotPasswordAsync(request, ct);
            return Success("If an account exists for this email, a password reset link has been sent.");
        }

        [HttpPost("reset-password")]
        [AllowAnonymous]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
        {
            await _auth.ResetPasswordAsync(request, ct);
            return Success("Password has been reset. Please log in.");
        }

        [HttpPost("change-password")]
        [Authorize]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
        {
            await _auth.ChangePasswordAsync(CurrentUserId, request, ct);
            // The token used for this request is no longer valid from here on.
            return Success("Password updated successfully. Please log in with your new password.");
        }

        /// <summary>JWTs are stateless; logout is handled by the client discarding the token.</summary>
        [HttpPost("logout")]
        [Authorize]
        public IActionResult Logout() => Success("Logged out.");
    }
}
