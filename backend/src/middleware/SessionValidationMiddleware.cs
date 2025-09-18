using ErrorOr;
using Taproom.Services;

namespace Taproom.Middleware;

public class SessionValidationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<SessionValidationMiddleware> _logger;

    public SessionValidationMiddleware(RequestDelegate next, ILogger<SessionValidationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IUserSessionService sessionService)
    {
        // Only apply to API routes that need authentication
        if (context.Request.Path.StartsWithSegments("/api") &&
            !context.Request.Path.StartsWithSegments("/api/health"))
        {
            // Get session ID from header first, then query (for SSE), then fallback to cookie
            var sessionId = context.Request.Headers["X-Session-Id"].FirstOrDefault();
            if (string.IsNullOrEmpty(sessionId))
            {
                sessionId = context.Request.Query["sessionId"].ToString();
            }
            if (string.IsNullOrEmpty(sessionId))
            {
                context.Request.Cookies.TryGetValue("TaproomSession", out sessionId);
            }

            if (string.IsNullOrEmpty(sessionId))
            {
                _logger.LogWarning("No session ID provided for {Path}", context.Request.Path);
                context.Response.StatusCode = 401;
                await context.Response.WriteAsJsonAsync(new { error = "User session required", code = "UNAUTHORIZED" });
                return;
            }

            _logger.LogDebug("Validating session ID: {SessionId} for {Path}", sessionId, context.Request.Path);

            var sessionResult = await sessionService.ValidateSessionAsync(sessionId);
            if (sessionResult.IsError || sessionResult.Value == null)
            {
                _logger.LogWarning("Session validation failed for session ID: {SessionId}", sessionId);
                context.Response.StatusCode = 401;
                await context.Response.WriteAsJsonAsync(new { error = "Invalid user session", code = "UNAUTHORIZED" });
                return;
            }

            var session = sessionResult.Value;
            // Add session data to context for controllers to use
            context.Items["UserId"] = session.Id;
            context.Items["UserNickname"] = session.Nickname;
            context.Items["UserSession"] = session;

            _logger.LogDebug("Session validated for user: {UserId} ({Nickname})", session.Id, session.Nickname);
        }

        await _next(context);
    }
}