using System.Net;
using System.Text.Json;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Models.Response;

namespace Photo.Admin.Backend.Middleware
{
    public class ExceptionHandlingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionHandlingMiddleware> _logger;

        public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                await HandleExceptionAsync(context, ex);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            var response = context.Response;
            response.ContentType = "application/json";

            var apiResponse = new ApiResponse<object>
            {
                Success = false,
                Data = null
            };

            switch (exception)
            {
                case AppException appEx:
                    response.StatusCode = (int)appEx.StatusCode;
                    apiResponse.Message = appEx.Message;
                    apiResponse.StatusCode = (int)appEx.StatusCode;

                    if (exception is ValidationException validationEx && validationEx.ValidationErrors.Any())
                    {
                        apiResponse.Errors = validationEx.ValidationErrors;
                    }

                    _logger.LogWarning(appEx, "Application exception: {Message}", appEx.Message);
                    break;

                case InvalidOperationException invalidOpEx:
                    response.StatusCode = (int)HttpStatusCode.Conflict;
                    apiResponse.Message = invalidOpEx.Message;
                    apiResponse.StatusCode = (int)HttpStatusCode.Conflict;
                    _logger.LogWarning(invalidOpEx, "Operation exception: {Message}", invalidOpEx.Message);
                    break;

                case ArgumentException argEx:
                    response.StatusCode = (int)HttpStatusCode.BadRequest;
                    apiResponse.Message = argEx.Message;
                    apiResponse.StatusCode = (int)HttpStatusCode.BadRequest;
                    _logger.LogWarning(argEx, "Argument exception: {Message}", argEx.Message);
                    break;

                default:
                    response.StatusCode = (int)HttpStatusCode.InternalServerError;
                    apiResponse.Message = "An unexpected error occurred. Please try again later.";
                    apiResponse.StatusCode = (int)HttpStatusCode.InternalServerError;

                    _logger.LogError(exception, "Unhandled exception: {Message}", exception.Message);

                    if (context.RequestServices.GetService<IWebHostEnvironment>()?.IsDevelopment() == true)
                    {
                        apiResponse.Message = exception.Message;
                        apiResponse.Errors = new List<ValidationError>
                        {
                            new ValidationError { Field = "Exception", Message = exception.StackTrace ?? "No stack trace available" }
                        };
                    }
                    break;
            }

            var result = JsonSerializer.Serialize(apiResponse, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });

            await response.WriteAsync(result);
        }
    }
}