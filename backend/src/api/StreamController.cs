using Microsoft.AspNetCore.Mvc;
using Taproom.Models.DTOs;
using Taproom.Services;
using Taproom.Extensions;
using ErrorOr;

namespace Taproom.Api;

[ApiController]
[Route("api/stream")]
public class StreamController : ControllerBase
{
    private readonly IChannelSubscriptionService _subscriptionService;

    public StreamController(IChannelSubscriptionService subscriptionService)
    {
        _subscriptionService = subscriptionService;
    }

    [HttpGet("channel/{channelId}")]
    public async Task SubscribeToChannel(
        string channelId,
        [FromQuery] string? lastEventId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(channelId))
        {
            Response.StatusCode = 400;
            await Response.WriteAsync("Channel ID is required");
            return;
        }

        // Get user session from context (validated by middleware)
        // Note: For SSE, we need to handle session from query parameter in middleware
        var session = HttpContext.GetUserSession();
        if (session == null)
        {
            Response.StatusCode = 401;
            await Response.WriteAsync("Invalid user session");
            return;
        }

        // Set SSE headers
        Response.ContentType = "text/event-stream";
        Response.Headers["Cache-Control"] = "no-cache";
        Response.Headers["Connection"] = "keep-alive";
        Response.Headers["Access-Control-Allow-Origin"] = "*";

        try
        {
            // Send immediate connection acknowledgment
            await Response.WriteAsync("data: {\"jsonrpc\":\"2.0\",\"method\":\"connected\",\"params\":{\"status\":\"ok\"}}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);

            var subscriptionResult = await _subscriptionService.SubscribeToChannelAsync(channelId, session.Id, lastEventId, cancellationToken);

            await subscriptionResult.MatchAsync(
                async eventStream =>
                {
                    try
                    {
                        await foreach (var eventData in eventStream.WithCancellation(cancellationToken))
                        {
                            await Response.WriteAsync(eventData, cancellationToken);
                            await Response.Body.FlushAsync(cancellationToken);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        // Client disconnected - this is normal
                    }
                    return Task.CompletedTask;
                },
                async errors =>
                {
                    var error = errors[0];
                    Response.StatusCode = error.Type switch
                    {
                        ErrorType.Validation => 400,
                        ErrorType.Unauthorized => 401,
                        ErrorType.NotFound => 404,
                        ErrorType.Conflict => 400,
                        _ => 500
                    };
                    await Response.WriteAsync($"Stream error: {error.Description}");
                    return Task.CompletedTask;
                }
            );
        }
        catch (OperationCanceledException)
        {
            // Client disconnected - this is normal
            return;
        }
        catch (Exception ex)
        {
            Response.StatusCode = 500;
            await Response.WriteAsync($"Unexpected stream error: {ex.Message}");
        }
    }
}