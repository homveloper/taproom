using Microsoft.AspNetCore.Mvc;
using Taproom.Models.DTOs;
using Taproom.Services;
using Taproom.Extensions;
using ErrorOr;

namespace Taproom.Api;

[ApiController]
[Route("api/messages")]
public class MessagesController : ControllerBase
{
    private readonly IMessageService _messageService;

    public MessagesController(IMessageService messageService)
    {
        _messageService = messageService;
    }

    [HttpPost]
    public async Task<ActionResult<MessageResponse>> SendMessage([FromBody] SendMessageRequest request)
    {
        var logger = HttpContext.RequestServices.GetRequiredService<ILogger<MessagesController>>();

        if (!ModelState.IsValid)
        {
            foreach (var kvp in ModelState)
            {
                foreach (var error in kvp.Value.Errors)
                {
                    logger.LogWarning("Validation failed: Field {Field} - {Error}", kvp.Key, error.ErrorMessage);
                }
            }

            return BadRequest(new ErrorResponse(
                "Validation failed",
                "VALIDATION_ERROR",
                ModelState
            ));
        }

        // Get user session from context (validated by middleware)
        var session = HttpContext.GetRequiredUserSession();

        var result = await _messageService.SendMessageAsync(
            request.ChannelId,
            session.Id,
            session.Nickname,
            request.Content
        );

        return result.Match(
            message => CreatedAtAction(
                nameof(GetMessageHistory),
                new { channelId = message.ChannelId },
                MessageResponse.FromMessage(message)
            ),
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

    [HttpGet("{channelId}")]
    public async Task<ActionResult<MessageHistoryResponse>> GetMessageHistory(
        string channelId,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 50)
    {
        if (string.IsNullOrWhiteSpace(channelId))
        {
            return BadRequest(new ErrorResponse("Channel ID is required", "VALIDATION_ERROR"));
        }

        if (limit <= 0 || limit > 100)
        {
            return BadRequest(new ErrorResponse("Limit must be between 1 and 100", "VALIDATION_ERROR"));
        }

        var result = await _messageService.GetMessageHistoryAsync(channelId, cursor, limit);

        return result.Match(
            success =>
            {
                var (messages, hasMore, nextCursor) = success;
                var response = new MessageHistoryResponse(
                    messages.Select(MessageResponse.FromMessage),
                    hasMore,
                    nextCursor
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
}