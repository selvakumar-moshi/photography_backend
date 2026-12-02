using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Models.Response;

namespace Photo.Admin.Backend.Controllers
{
    /// <summary>
    /// Exceptions thrown by services (AppException and subclasses) are translated into
    /// ApiResponse envelopes by ExceptionHandlingMiddleware, so actions don't need try/catch.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public abstract class BaseApiController : ControllerBase
    {
        protected string CurrentUserId =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedException();

        protected IActionResult Success<T>(string message, T data, int statusCode = 200) =>
            StatusCode(statusCode, new ApiResponse<T>
            {
                Success = true,
                Message = message,
                Data = data,
                StatusCode = statusCode
            });

        protected IActionResult Success(string message, int statusCode = 200) =>
            StatusCode(statusCode, new ApiResponse<object>
            {
                Success = true,
                Message = message,
                StatusCode = statusCode
            });
    }
}
