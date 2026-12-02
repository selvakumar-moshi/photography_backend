using Photo.Admin.Backend.Models.Response;
using System.Net;

namespace Photo.Admin.Backend.Exceptions
{
    public class AppException : Exception
    {
        public HttpStatusCode StatusCode { get; }
        public string? ErrorCode { get; }

        public AppException(string message, HttpStatusCode statusCode = HttpStatusCode.BadRequest, string? errorCode = null)
            : base(message)
        {
            StatusCode = statusCode;
            ErrorCode = errorCode;
        }
    }

    public class NotFoundException : AppException
    {
        public NotFoundException(string entity, string id)
            : base($"{entity} with ID '{id}' not found", HttpStatusCode.NotFound, "NOT_FOUND") { }

        public NotFoundException(string message)
            : base(message, HttpStatusCode.NotFound, "NOT_FOUND") { }
    }

    public class ConflictException : AppException
    {
        public ConflictException(string message)
            : base(message, HttpStatusCode.Conflict, "CONFLICT") { }
    }

    public class ValidationException : AppException
    {
        public List<ValidationError> ValidationErrors { get; }

        public ValidationException(List<ValidationError> errors)
            : base("Validation failed", HttpStatusCode.BadRequest, "VALIDATION_ERROR")
        {
            ValidationErrors = errors;
        }

        public ValidationException(string message)
            : base(message, HttpStatusCode.BadRequest, "VALIDATION_ERROR")
        {
            ValidationErrors = new List<ValidationError>();
        }
    }

    public class UnauthorizedException : AppException
    {
        public UnauthorizedException(string message = "Authentication required. Please login.")
            : base(message, HttpStatusCode.Unauthorized, "UNAUTHORIZED") { }
    }

    public class ForbiddenException : AppException
    {
        public ForbiddenException(string message = "Access denied")
            : base(message, HttpStatusCode.Forbidden, "FORBIDDEN") { }
    }

    public class BadRequestException : AppException
    {
        public BadRequestException(string message)
            : base(message, HttpStatusCode.BadRequest, "BAD_REQUEST") { }
    }
}