using System.Net;
using System.Text.Json;
using Serilog;

namespace Taproom.Middleware;

public class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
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
            _logger.LogError(ex, "Unhandled exception occurred. Request: {Method} {Path}",
                context.Request.Method, context.Request.Path);

            await HandleExceptionAsync(context, ex, _logger);
        }
    }

    private static async Task HandleExceptionAsync(HttpContext context, Exception exception, ILogger<ErrorHandlingMiddleware> logger)
    {
        var response = context.Response;
        response.ContentType = "application/json";

        var errorResponse = new ErrorResponse();

        switch (exception)
        {
            case ValidationException validationEx:
                response.StatusCode = (int)HttpStatusCode.BadRequest;
                errorResponse.Error = "Validation failed";
                errorResponse.Message = validationEx.Message;
                errorResponse.Details = validationEx.ValidationErrors;
                break;

            case UnauthorizedAccessException:
                response.StatusCode = (int)HttpStatusCode.Unauthorized;
                errorResponse.Error = "Unauthorized";
                errorResponse.Message = "Authentication required or invalid session";
                break;

            case ArgumentException argumentEx:
                response.StatusCode = (int)HttpStatusCode.BadRequest;
                errorResponse.Error = "Invalid argument";
                errorResponse.Message = argumentEx.Message;
                break;

            case KeyNotFoundException:
                response.StatusCode = (int)HttpStatusCode.NotFound;
                errorResponse.Error = "Resource not found";
                errorResponse.Message = "The requested resource could not be found";
                break;

            case InvalidOperationException invalidOpEx when invalidOpEx.Message.Contains("Rate limit"):
                response.StatusCode = (int)HttpStatusCode.TooManyRequests;
                errorResponse.Error = "Rate limit exceeded";
                errorResponse.Message = invalidOpEx.Message;
                break;

            case TimeoutException:
                response.StatusCode = (int)HttpStatusCode.RequestTimeout;
                errorResponse.Error = "Request timeout";
                errorResponse.Message = "The request took too long to process";
                break;

            case TaskCanceledException:
                response.StatusCode = (int)HttpStatusCode.RequestTimeout;
                errorResponse.Error = "Request cancelled";
                errorResponse.Message = "The request was cancelled or timed out";
                break;

            case InvalidOperationException invalidOpEx:
                response.StatusCode = (int)HttpStatusCode.Conflict;
                errorResponse.Error = "Invalid operation";
                errorResponse.Message = invalidOpEx.Message;
                break;

            default:
                response.StatusCode = (int)HttpStatusCode.InternalServerError;
                errorResponse.Error = "Internal server error";
                errorResponse.Message = "An unexpected error occurred";

                // Log the full exception for internal server errors
                Log.Error(exception, "Unhandled exception in ErrorHandlingMiddleware");
                break;
        }

        // Add correlation ID for tracking
        if (context.Items.ContainsKey("CorrelationId"))
        {
            errorResponse.CorrelationId = context.Items["CorrelationId"]?.ToString();
        }

        // Add timestamp
        errorResponse.Timestamp = DateTimeOffset.UtcNow;

        var jsonResponse = JsonSerializer.Serialize(errorResponse, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        });

        await response.WriteAsync(jsonResponse);
    }
}

public class ErrorResponse
{
    public string Error { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public object? Details { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset Timestamp { get; set; }
}

public class ValidationException : Exception
{
    public object? ValidationErrors { get; }

    public ValidationException(string message) : base(message)
    {
    }

    public ValidationException(string message, object validationErrors) : base(message)
    {
        ValidationErrors = validationErrors;
    }

    public ValidationException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

// Extension method for easier registration
public static class ErrorHandlingMiddlewareExtensions
{
    public static IApplicationBuilder UseErrorHandling(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<ErrorHandlingMiddleware>();
    }
}