using ErrorOr;
using Taproom.Models;
using Taproom.Repositories;

namespace Taproom.Services;

public interface IMessageService
{
    Task<ErrorOr<Message>> SendMessageAsync(string channelId, string userId, string nickname, string content);
    Task<ErrorOr<(IEnumerable<Message> Messages, bool HasMore, string? NextCursor)>> GetMessageHistoryAsync(
        string channelId, string? cursor = null, int limit = 50);
    Task<ErrorOr<Message?>> GetMessageByIdAsync(string channelId, string messageId);
}

public class MessageService : IMessageService
{
    private readonly IMessageRepository _messageRepository;
    private readonly IChannelRepository _channelRepository;
    private readonly IUserSessionRepository _sessionRepository;
    private readonly IRateLimitRepository _rateLimitRepository;

    public MessageService(
        IMessageRepository messageRepository,
        IChannelRepository channelRepository,
        IUserSessionRepository sessionRepository,
        IRateLimitRepository rateLimitRepository)
    {
        _messageRepository = messageRepository;
        _channelRepository = channelRepository;
        _sessionRepository = sessionRepository;
        _rateLimitRepository = rateLimitRepository;
    }

    public async Task<ErrorOr<Message>> SendMessageAsync(string channelId, string userId, string nickname, string content)
    {
        // Validate input
        if (string.IsNullOrWhiteSpace(channelId))
            return Error.Validation("Channel ID is required");
        if (string.IsNullOrWhiteSpace(userId))
            return Error.Validation("User ID is required");
        if (string.IsNullOrWhiteSpace(nickname))
            return Error.Validation("Nickname is required");
        if (string.IsNullOrWhiteSpace(content))
            return Error.Validation("Message content is required");
        if (content.Length > 500)
            return Error.Validation("Message content too long");

        // Check if user session exists
        var sessionResult = await _sessionRepository.GetSessionAsync(userId);
        if (sessionResult.IsError)
            return sessionResult.Errors;
        if (sessionResult.Value == null)
            return Error.Unauthorized("User session not found");

        // Check if channel exists
        var channelExistsResult = await _channelRepository.ChannelExistsAsync(channelId);
        if (channelExistsResult.IsError)
            return channelExistsResult.Errors;
        if (!channelExistsResult.Value)
            return Error.NotFound("Channel not found");

        // Check for duplicate messages
        var isDuplicateResult = await _rateLimitRepository.IsDuplicateMessageAsync(userId, content);
        if (isDuplicateResult.IsError)
            return isDuplicateResult.Errors;
        if (isDuplicateResult.Value)
            return Error.Conflict("Duplicate message detected");

        // Track duplicate message
        var incrementResult = await _rateLimitRepository.IncrementDuplicateCountAsync(userId, content);
        if (incrementResult.IsError)
            return incrementResult.Errors;

        // Create and store message
        var message = new Message
        {
            ChannelId = channelId,
            UserId = userId,
            Nickname = nickname,
            Content = content,
            Type = MessageType.User,
            Timestamp = DateTime.UtcNow
        };

        var messageIdResult = await _messageRepository.AddMessageAsync(message);
        if (messageIdResult.IsError)
            return messageIdResult.Errors;
        message.Id = messageIdResult.Value;

        // Update channel last activity
        var updateActivityResult = await _channelRepository.UpdateLastActivityAsync(channelId, DateTime.UtcNow);
        if (updateActivityResult.IsError)
            return updateActivityResult.Errors;

        // Update user's last seen
        var updateLastSeenResult = await _sessionRepository.UpdateLastSeenAsync(userId, DateTime.UtcNow, messageIdResult.Value);
        if (updateLastSeenResult.IsError)
            return updateLastSeenResult.Errors;

        return message;
    }

    public async Task<ErrorOr<(IEnumerable<Message> Messages, bool HasMore, string? NextCursor)>> GetMessageHistoryAsync(
        string channelId, string? cursor = null, int limit = 50)
    {
        // Validate input
        if (string.IsNullOrWhiteSpace(channelId))
            return Error.Validation("Channel ID is required");
        if (limit <= 0 || limit > 100)
            return Error.Validation("Limit must be between 1 and 100");

        // Check if channel exists
        var channelExistsResult = await _channelRepository.ChannelExistsAsync(channelId);
        if (channelExistsResult.IsError)
            return channelExistsResult.Errors;
        if (!channelExistsResult.Value)
            return Error.NotFound("Channel not found");

        return await _messageRepository.GetMessageHistoryAsync(channelId, cursor, limit);
    }

    public async Task<ErrorOr<Message?>> GetMessageByIdAsync(string channelId, string messageId)
    {
        if (string.IsNullOrWhiteSpace(channelId))
            return Error.Validation("Channel ID is required");
        if (string.IsNullOrWhiteSpace(messageId))
            return Error.Validation("Message ID is required");

        return await _messageRepository.GetMessageByIdAsync(channelId, messageId);
    }
}