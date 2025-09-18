using Microsoft.AspNetCore.Mvc;
using Taproom.Models.DTOs;
using Taproom.Services;
using Taproom.Extensions;
using ErrorOr;

namespace Taproom.Api;

[ApiController]
[Route("api/channels")]
public class ChannelsController : ControllerBase
{
    private readonly IChannelService _channelService;

    public ChannelsController(IChannelService channelService)
    {
        _channelService = channelService;
    }

    [HttpGet]
    public async Task<ActionResult<ChannelListResponse>> GetChannels()
    {
        // Get current user session from context (optional for this endpoint)
        var currentUserId = HttpContext.GetUserId();

        var result = await _channelService.GetChannelsAsync(currentUserId);

        return result.Match(
            channels =>
            {
                var response = new ChannelListResponse(
                    channels.Select(c => ChannelInfo.FromChannel(c, false)) // TODO: Determine isActive based on user's current channel
                );
                return Ok(response);
            },
            errors => errors[0].Type switch
            {
                ErrorType.Validation => BadRequest(new ErrorResponse(errors[0].Description, "VALIDATION_ERROR")),
                ErrorType.Unauthorized => Unauthorized(new ErrorResponse(errors[0].Description, "UNAUTHORIZED")),
                ErrorType.NotFound => NotFound(new ErrorResponse(errors[0].Description, "NOT_FOUND")),
                ErrorType.Conflict => BadRequest(new ErrorResponse(errors[0].Description, "CONFLICT")),
                _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
            }
        );
    }

    [HttpPost("join")]
    public async Task<ActionResult<ChannelJoinResponse>> JoinChannel([FromBody] JoinChannelRequest request)
    {
        var logger = HttpContext.RequestServices.GetRequiredService<ILogger<ChannelsController>>();

        logger.LogInformation("Channel join request: {@Request}", request);

        if (!ModelState.IsValid)
        {
            logger.LogWarning("Channel join validation failed: {@ModelState}", ModelState);
            return BadRequest(new ErrorResponse(
                "Validation failed",
                "VALIDATION_ERROR",
                ModelState
            ));
        }

        // Get user session from context (validated by middleware)
        var session = HttpContext.GetRequiredUserSession();
        logger.LogInformation("Session validated for user: {UserId} ({Nickname})", session.Id, session.Nickname);

        logger.LogInformation("Attempting to join channel: {ChannelName} for user: {UserId}", request.ChannelName, session.Id);
        var channelResult = await _channelService.JoinChannelAsync(request.ChannelName, session.Id);

        return await channelResult.MatchAsync<ActionResult<ChannelJoinResponse>>(
            async channel =>
            {
                logger.LogInformation("Successfully joined channel: {ChannelId}", channel.Id);
                var messagesResult = await _channelService.GetRecentMessagesAsync(channel.Id, 10);

                return messagesResult.Match(
                    recentMessages =>
                    {
                        var response = new ChannelJoinResponse(
                            ChannelInfo.FromChannel(channel, true),
                            recentMessages.Select(MessageResponse.FromMessage),
                            channel.ActiveUsers.Count
                        );

                        // Return 201 for new channel, 200 for existing
                        var statusCode = channel.CreatedAt > DateTime.UtcNow.AddMinutes(-1) ? 201 : 200;
                        return StatusCode(statusCode, response);
                    },
                    errors => errors[0].Type switch
                    {
                        ErrorType.Validation => BadRequest(new ErrorResponse(errors[0].Description, "VALIDATION_ERROR")),
                        ErrorType.Unauthorized => Unauthorized(new ErrorResponse(errors[0].Description, "UNAUTHORIZED")),
                        ErrorType.NotFound => NotFound(new ErrorResponse(errors[0].Description, "NOT_FOUND")),
                        ErrorType.Conflict => BadRequest(new ErrorResponse(errors[0].Description, "CONFLICT")),
                        _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
                    }
                );
            },
            errors => Task.FromResult<ActionResult<ChannelJoinResponse>>(errors[0].Type switch
            {
                ErrorType.Validation => BadRequest(new ErrorResponse(errors[0].Description, "VALIDATION_ERROR")),
                ErrorType.Unauthorized => Unauthorized(new ErrorResponse(errors[0].Description, "UNAUTHORIZED")),
                ErrorType.NotFound => NotFound(new ErrorResponse(errors[0].Description, "NOT_FOUND")),
                ErrorType.Conflict => BadRequest(new ErrorResponse(errors[0].Description, "CONFLICT")),
                _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
            })
        );
    }

    [HttpDelete("{channelId}/leave")]
    public async Task<ActionResult> LeaveChannel(string channelId)
    {
        if (string.IsNullOrWhiteSpace(channelId))
        {
            return BadRequest(new ErrorResponse("Channel ID is required", "VALIDATION_ERROR"));
        }

        // Get user session from context (validated by middleware)
        var session = HttpContext.GetRequiredUserSession();

        var result = await _channelService.LeaveChannelAsync(channelId, session.Id);

        return result.Match<ActionResult>(
            success => success ? NoContent() : NotFound(new ErrorResponse("Channel not found or user not in channel", "NOT_FOUND")),
            errors => errors[0].Type switch
            {
                ErrorType.Validation => BadRequest(new ErrorResponse(errors[0].Description, "VALIDATION_ERROR")),
                ErrorType.Unauthorized => Unauthorized(new ErrorResponse(errors[0].Description, "UNAUTHORIZED")),
                ErrorType.NotFound => NotFound(new ErrorResponse(errors[0].Description, "NOT_FOUND")),
                ErrorType.Conflict => BadRequest(new ErrorResponse(errors[0].Description, "CONFLICT")),
                _ => StatusCode(500, new ErrorResponse("Internal error", "INTERNAL_ERROR"))
            }
        );
    }
}