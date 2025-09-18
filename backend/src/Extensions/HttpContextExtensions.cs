using Taproom.Models;

namespace Taproom.Extensions;

public static class HttpContextExtensions
{
    public static string? GetUserId(this HttpContext context)
    {
        return context.Items["UserId"] as string;
    }

    public static string? GetUserNickname(this HttpContext context)
    {
        return context.Items["UserNickname"] as string;
    }

    public static UserSession? GetUserSession(this HttpContext context)
    {
        return context.Items["UserSession"] as UserSession;
    }

    public static string GetRequiredUserId(this HttpContext context)
    {
        var userId = context.GetUserId();
        if (string.IsNullOrEmpty(userId))
        {
            throw new UnauthorizedAccessException("User session not found in context");
        }
        return userId;
    }

    public static UserSession GetRequiredUserSession(this HttpContext context)
    {
        var session = context.GetUserSession();
        if (session == null)
        {
            throw new UnauthorizedAccessException("User session not found in context");
        }
        return session;
    }
}