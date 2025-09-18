using System.Text.RegularExpressions;
using ErrorOr;
using Taproom.Models;
using Taproom.Repositories;

namespace Taproom.Services;

public interface IChannelService
{
    Task<ErrorOr<Channel>> JoinChannelAsync(string channelName, string userId);
    Task<ErrorOr<bool>> LeaveChannelAsync(string channelId, string userId);
    Task<ErrorOr<IEnumerable<Channel>>> GetChannelsAsync(string? currentUserId = null);
    Task<ErrorOr<Channel>> GetChannelAsync(string channelId);
    Task<ErrorOr<IEnumerable<Message>>> GetRecentMessagesAsync(string channelId, int limit = 10);
}

public class ChannelService : IChannelService
{
    private readonly IChannelRepository _channelRepository;
    private readonly IMessageRepository _messageRepository;
    private readonly IUserSessionRepository _sessionRepository;
    private static readonly Regex ChannelNameRegex = new(@"^[a-zA-Z0-9\s]+$", RegexOptions.Compiled);

    public ChannelService(
        IChannelRepository channelRepository,
        IMessageRepository messageRepository,
        IUserSessionRepository sessionRepository)
    {
        _channelRepository = channelRepository;
        _messageRepository = messageRepository;
        _sessionRepository = sessionRepository;
    }

    public async Task<ErrorOr<Channel>> JoinChannelAsync(string channelName, string userId)
    {
        // Validate input
        if (string.IsNullOrWhiteSpace(channelName))
            return Error.Validation("ChannelName.Required", "Channel name is required");
        if (channelName.Length > 50)
            return Error.Validation("ChannelName.TooLong", "Channel name too long");
        if (!ChannelNameRegex.IsMatch(channelName))
            return Error.Validation("ChannelName.InvalidCharacters", "Channel name contains invalid characters");
        if (string.IsNullOrWhiteSpace(userId))
            return Error.Validation("UserId.Required", "User ID is required");

        // Check if user session exists
        var sessionResult = await _sessionRepository.GetSessionAsync(userId);
        if (sessionResult.IsError)
            return sessionResult.Errors;

        var session = sessionResult.Value;
        if (session == null)
            return Error.Unauthorized("Session.NotFound", "User session not found");

        var channelId = channelName.Trim().ToLowerInvariant();

        // Try to get existing channel
        var channelResult = await _channelRepository.GetChannelAsync(channelId);
        if (channelResult.IsError)
            return channelResult.Errors;

        var channel = channelResult.Value;
        bool isNewChannel = channel == null;

        if (channel == null)
        {
            // Create new channel
            channel = new Channel
            {
                Id = channelId,
                Name = channelName.Trim(),
                Description = null,
                CreatedAt = DateTime.UtcNow,
                LastActivityAt = DateTime.UtcNow,
                ActiveUsers = new HashSet<string>()
            };

            var createResult = await _channelRepository.CreateChannelAsync(channel);
            if (createResult.IsError)
                return createResult.Errors;

            channel = createResult.Value;
        }

        // Add user to channel
        var addUserResult = await _channelRepository.AddUserToChannelAsync(channelId, userId);
        if (addUserResult.IsError)
            return addUserResult.Errors;

        // Update user's current channel
        session.CurrentChannelId = channelId;
        var updateSessionResult = await _sessionRepository.UpdateSessionAsync(session);
        if (updateSessionResult.IsError)
            return updateSessionResult.Errors;

        // Send system message for join
        var systemMessage = new Message
        {
            ChannelId = channelId,
            UserId = "system",
            Nickname = "System",
            Content = $"{session.Nickname} joined the channel",
            Type = MessageType.System,
            Timestamp = DateTime.UtcNow
        };

        var addMessageResult = await _messageRepository.AddMessageAsync(systemMessage);
        if (addMessageResult.IsError)
            return addMessageResult.Errors;

        // Update channel activity
        var updateActivityResult = await _channelRepository.UpdateLastActivityAsync(channelId, DateTime.UtcNow);
        if (updateActivityResult.IsError)
            return updateActivityResult.Errors;

        // Refresh channel data to get updated user count
        var refreshResult = await _channelRepository.GetChannelAsync(channelId);
        if (refreshResult.IsError)
            return refreshResult.Errors;

        return refreshResult.Value ?? channel;
    }

    public async Task<ErrorOr<bool>> LeaveChannelAsync(string channelId, string userId)
    {
        if (string.IsNullOrWhiteSpace(channelId))
            return Error.Validation("ChannelId.Required", "Channel ID is required");
        if (string.IsNullOrWhiteSpace(userId))
            return Error.Validation("UserId.Required", "User ID is required");

        // Check if user session exists
        var sessionResult = await _sessionRepository.GetSessionAsync(userId);
        if (sessionResult.IsError)
            return sessionResult.Errors;

        var session = sessionResult.Value;
        if (session == null)
            return Error.Unauthorized("Session.NotFound", "User session not found");

        // Check if channel exists
        var channelExistsResult = await _channelRepository.ChannelExistsAsync(channelId);
        if (channelExistsResult.IsError)
            return channelExistsResult.Errors;

        if (!channelExistsResult.Value)
            return Error.NotFound("Channel.NotFound", "Channel not found");

        // Remove user from channel
        var removeResult = await _channelRepository.RemoveUserFromChannelAsync(channelId, userId);
        if (removeResult.IsError)
            return removeResult.Errors;

        var removed = removeResult.Value;

        if (removed)
        {
            // Update user's current channel if this was their active channel
            if (session.CurrentChannelId == channelId)
            {
                session.CurrentChannelId = null;
                var updateSessionResult = await _sessionRepository.UpdateSessionAsync(session);
                if (updateSessionResult.IsError)
                    return updateSessionResult.Errors;
            }

            // Send system message for leave
            var systemMessage = new Message
            {
                ChannelId = channelId,
                UserId = "system",
                Nickname = "System",
                Content = $"{session.Nickname} left the channel",
                Type = MessageType.System,
                Timestamp = DateTime.UtcNow
            };

            var addMessageResult = await _messageRepository.AddMessageAsync(systemMessage);
            if (addMessageResult.IsError)
                return addMessageResult.Errors;

            // Update channel activity
            var updateActivityResult = await _channelRepository.UpdateLastActivityAsync(channelId, DateTime.UtcNow);
            if (updateActivityResult.IsError)
                return updateActivityResult.Errors;
        }

        return removed;
    }

    public async Task<ErrorOr<IEnumerable<Channel>>> GetChannelsAsync(string? currentUserId = null)
    {
        var channelsResult = await _channelRepository.GetAllChannelsAsync();
        if (channelsResult.IsError)
            return channelsResult.Errors;

        var channels = channelsResult.Value;

        if (currentUserId != null)
        {
            var sessionResult = await _sessionRepository.GetSessionAsync(currentUserId);
            if (sessionResult.IsError)
                return sessionResult.Errors;

            var session = sessionResult.Value;
            if (session != null)
            {
                // Mark channels as active if user is in them
                foreach (var channel in channels)
                {
                    // This is a simple approach - in a real app you might want to track this differently
                    // For now, we'll just mark the current channel as active
                    if (channel.Id == session.CurrentChannelId)
                    {
                        // Channel entity doesn't have IsActive property in model,
                        // this would be handled in the API response mapping
                    }
                }
            }
        }

        return channels.ToList();
    }

    public async Task<ErrorOr<Channel>> GetChannelAsync(string channelId)
    {
        if (string.IsNullOrWhiteSpace(channelId))
            return Error.Validation("ChannelId.Required", "Channel ID is required");

        var result = await _channelRepository.GetChannelAsync(channelId);
        if (result.IsError)
            return result.Errors;

        if (result.Value == null)
            return Error.NotFound("Channel.NotFound", "Channel not found");

        return result.Value;
    }

    public async Task<ErrorOr<IEnumerable<Message>>> GetRecentMessagesAsync(string channelId, int limit = 10)
    {
        if (string.IsNullOrWhiteSpace(channelId))
            return Error.Validation("ChannelId.Required", "Channel ID is required");
        if (limit <= 0 || limit > 50)
            return Error.Validation("Limit.Invalid", "Limit must be between 1 and 50");

        var result = await _messageRepository.GetMessageHistoryAsync(channelId, null, limit);
        if (result.IsError)
            return result.Errors;

        var (messages, _, _) = result.Value;
        return messages.ToList();
    }
}