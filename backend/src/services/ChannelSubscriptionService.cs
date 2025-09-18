using System.Text.Json;
using ErrorOr;
using Taproom.Models;
using Taproom.Repositories;

namespace Taproom.Services;

public interface IChannelSubscriptionService
{
    Task<ErrorOr<IAsyncEnumerable<string>>> SubscribeToChannelAsync(string channelId, string userId, string? lastEventId = null, CancellationToken cancellationToken = default);
    Task<ErrorOr<Success>> NotifyChannelSubscribersAsync(string channelId, object eventData, string eventType = "newMessage");
}

public class ChannelSubscriptionService : IChannelSubscriptionService
{
    private readonly IMessageRepository _messageRepository;
    private readonly IChannelRepository _channelRepository;
    private readonly IUserSessionRepository _sessionRepository;

    public ChannelSubscriptionService(
        IMessageRepository messageRepository,
        IChannelRepository channelRepository,
        IUserSessionRepository sessionRepository)
    {
        _messageRepository = messageRepository;
        _channelRepository = channelRepository;
        _sessionRepository = sessionRepository;
    }

    public async Task<ErrorOr<IAsyncEnumerable<string>>> SubscribeToChannelAsync(
        string channelId, string userId, string? lastEventId = null, CancellationToken cancellationToken = default)
    {
        // Validate inputs
        if (string.IsNullOrWhiteSpace(channelId))
            return Error.Validation("ChannelId.Required", "Channel ID is required");
        if (string.IsNullOrWhiteSpace(userId))
            return Error.Validation("UserId.Required", "User ID is required");

        // Validate user session
        var sessionResult = await _sessionRepository.GetSessionAsync(userId);
        if (sessionResult.IsError)
            return sessionResult.Errors;

        var session = sessionResult.Value;
        if (session == null)
            return Error.Unauthorized("Session.NotFound", "User session not found");

        // Ensure channel exists - create if it doesn't exist
        var channelExistsResult = await _channelRepository.ChannelExistsAsync(channelId);
        if (channelExistsResult.IsError)
            return channelExistsResult.Errors;

        if (!channelExistsResult.Value)
        {
            // Create default channel if it doesn't exist
            var channel = new Channel
            {
                Id = channelId,
                Name = $"#{channelId}",
                Description = "Default channel",
                CreatedAt = DateTime.UtcNow,
                LastActivityAt = DateTime.UtcNow
            };
            var createResult = await _channelRepository.CreateChannelAsync(channel);
            if (createResult.IsError)
                return createResult.Errors;
        }

        return ErrorOrFactory.From(StreamChannelEventsAsync(channelId, userId, lastEventId, cancellationToken));
    }

    private async IAsyncEnumerable<string> StreamChannelEventsAsync(
        string channelId, string userId, string? lastEventId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var connectionId = Guid.NewGuid().ToString();

        // Update session with connection ID
        var updateResult = await _sessionRepository.UpdateSessionActivityAsync(userId, DateTime.UtcNow, connectionId);
        // Note: For streaming, we'll log errors but continue streaming
        if (updateResult.IsError)
        {
            // In a production system, you'd want to log this error
            // For now, we'll continue with the stream
        }

        // Send initial heartbeat
        yield return FormatServerSentEvent("heartbeat", new {
            type = "connected",
            timestamp = DateTime.UtcNow.ToString("O"),
            channelId = channelId
        }, "system-heartbeat-" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

        // If lastEventId is provided, send missed messages first
        if (!string.IsNullOrEmpty(lastEventId) && lastEventId.StartsWith("system-") == false)
        {
            var missedMessagesResult = await _messageRepository.GetMessagesAfterAsync(channelId, lastEventId);
            if (!missedMessagesResult.IsError)
            {
                var missedMessages = missedMessagesResult.Value;
                foreach (var message in missedMessages)
                {
                    yield return FormatServerSentEvent("newMessage", message, message.Id);
                }
            }
        }

        // Main polling loop for new messages
        var lastCheckTime = DateTime.UtcNow;
        var heartbeatCounter = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            var eventsToYield = new List<string>();

            try
            {
                // Check for new messages since last check
                // In a production system, this would use Redis pub/sub or keyspace notifications
                // For MVP, we'll use polling with reasonable intervals

                // Get the latest message to use as cursor
                var historyResult = await _messageRepository.GetMessageHistoryAsync(channelId, null, 1);
                if (!historyResult.IsError)
                {
                    var (recentMessages, _, _) = historyResult.Value;
                    var latestMessage = recentMessages.FirstOrDefault();

                    if (latestMessage != null && latestMessage.Timestamp > lastCheckTime)
                    {
                        // Get all messages since last check
                        var newMessagesResult = await GetMessagesSinceAsync(channelId, lastCheckTime);
                        if (!newMessagesResult.IsError)
                        {
                            var newMessages = newMessagesResult.Value;
                            foreach (var message in newMessages.OrderBy(m => m.Timestamp))
                            {
                                eventsToYield.Add(FormatServerSentEvent("newMessage", message, message.Id));
                            }
                        }
                        lastCheckTime = DateTime.UtcNow;
                    }
                }

                // Send heartbeat every 30 seconds
                heartbeatCounter++;
                if (heartbeatCounter % 30 == 0) // Assuming 1-second intervals
                {
                    eventsToYield.Add(FormatServerSentEvent("heartbeat", new {
                        type = "ping",
                        timestamp = DateTime.UtcNow.ToString("O")
                    }, "system-heartbeat-" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));

                    // Update session activity
                    var sessionUpdateResult = await _sessionRepository.UpdateSessionActivityAsync(userId, DateTime.UtcNow);
                    // Log errors but continue streaming
                    if (sessionUpdateResult.IsError)
                    {
                        // In a production system, you'd want to log this error
                    }
                }

                // Wait before next poll (1 second for responsiveness)
                await Task.Delay(1000, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                // Send error event and continue
                eventsToYield.Add(FormatServerSentEvent("error", new {
                    error = "Internal server error",
                    message = ex.Message
                }, "system-error-" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));

                await Task.Delay(5000, cancellationToken); // Longer delay after error
            }

            foreach (var eventData in eventsToYield)
            {
                yield return eventData;
            }
        }
    }

    private async Task<ErrorOr<IEnumerable<Message>>> GetMessagesSinceAsync(string channelId, DateTime since)
    {
        // Get recent messages and filter by timestamp
        // This is a simple approach - in production you'd want more efficient querying
        var result = await _messageRepository.GetMessageHistoryAsync(channelId, null, 100);
        if (result.IsError)
            return result.Errors;

        var (messages, _, _) = result.Value;
        return messages.Where(m => m.Timestamp > since).ToList();
    }

    private static string FormatServerSentEvent(string eventType, object data, string? id = null)
    {
        var jsonData = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            method = eventType,
            @params = data
        });

        var eventString = $"event: {eventType}\n";
        if (!string.IsNullOrEmpty(id))
        {
            eventString += $"id: {id}\n";
        }
        eventString += $"data: {jsonData}\n\n";

        return eventString;
    }

    public async Task<ErrorOr<Success>> NotifyChannelSubscribersAsync(string channelId, object eventData, string eventType = "newMessage")
    {
        // In a production system, this would publish to Redis pub/sub
        // For MVP, the polling mechanism in StreamChannelEventsAsync handles this
        await Task.CompletedTask;
        return new Success();
    }
}