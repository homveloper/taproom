using StackExchange.Redis;
using System.Text.Json;
using ErrorOr;
using Taproom.Models;

namespace Taproom.Repositories.Redis;

public class RedisMessageRepository : IMessageRepository
{
    private readonly IRedisConnectionFactory _connectionFactory;

    public RedisMessageRepository(IRedisConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<ErrorOr<string>> AddMessageAsync(Message message)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var streamKey = $"channel:{message.ChannelId}:messages";

            var fields = new NameValueEntry[]
            {
                new("channelId", message.ChannelId),
                new("userId", message.UserId),
                new("nickname", message.Nickname),
                new("content", message.Content),
                new("type", message.Type.ToString()),
                new("timestamp", message.Timestamp.ToString("O"))
            };

            var streamId = await db.StreamAddAsync(streamKey, fields);

            // Set TTL for message retention (30 days)
            await db.KeyExpireAsync(streamKey, TimeSpan.FromDays(30));

            return streamId.ToString();
        }
        catch (RedisException ex)
        {
            return Error.Failure($"Redis operation failed: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure($"Database operation failed: {ex.Message}");
        }
    }

    public async Task<ErrorOr<(IEnumerable<Message> Messages, bool HasMore, string? NextCursor)>> GetMessageHistoryAsync(
        string channelId, string? cursor = null, int limit = 50)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var streamKey = $"channel:{channelId}:messages";

            // Use cursor for pagination, or start from the end
            var startId = cursor ?? "+";
            var endId = "-";

            var entries = await db.StreamRangeAsync(streamKey, startId, endId, limit + 1, Order.Descending);

            var messages = new List<Message>();
            var hasMore = entries.Length > limit;

            // Take only the requested number of messages
            var messagesToProcess = hasMore ? entries.Take(limit) : entries;

            foreach (var entry in messagesToProcess)
            {
                var message = new Message
                {
                    Id = entry.Id,
                    ChannelId = entry.Values.FirstOrDefault(v => v.Name == "channelId").Value,
                    UserId = entry.Values.FirstOrDefault(v => v.Name == "userId").Value,
                    Nickname = entry.Values.FirstOrDefault(v => v.Name == "nickname").Value,
                    Content = entry.Values.FirstOrDefault(v => v.Name == "content").Value,
                    Type = Enum.Parse<MessageType>(entry.Values.FirstOrDefault(v => v.Name == "type").Value),
                    Timestamp = DateTime.Parse(entry.Values.FirstOrDefault(v => v.Name == "timestamp").Value)
                };
                messages.Add(message);
            }

            var nextCursor = hasMore ? entries.Last().Id.ToString() : null;

            return (messages, hasMore, nextCursor);
        }
        catch (RedisException ex)
        {
            return Error.Failure($"Redis operation failed: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure($"Database operation failed: {ex.Message}");
        }
    }

    public async Task<ErrorOr<Message?>> GetMessageByIdAsync(string channelId, string messageId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var streamKey = $"channel:{channelId}:messages";

            var entries = await db.StreamRangeAsync(streamKey, messageId, messageId);
            var entry = entries.FirstOrDefault();

            if (entry.Id.IsNull)
                return (Message?)null;

            return new Message
            {
                Id = entry.Id,
                ChannelId = entry.Values.FirstOrDefault(v => v.Name == "channelId").Value,
                UserId = entry.Values.FirstOrDefault(v => v.Name == "userId").Value,
                Nickname = entry.Values.FirstOrDefault(v => v.Name == "nickname").Value,
                Content = entry.Values.FirstOrDefault(v => v.Name == "content").Value,
                Type = Enum.Parse<MessageType>(entry.Values.FirstOrDefault(v => v.Name == "type").Value),
                Timestamp = DateTime.Parse(entry.Values.FirstOrDefault(v => v.Name == "timestamp").Value)
            };
        }
        catch (RedisException ex)
        {
            return Error.Failure($"Redis operation failed: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure($"Database operation failed: {ex.Message}");
        }
    }

    public async Task<ErrorOr<IEnumerable<Message>>> GetMessagesAfterAsync(string channelId, string streamId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var streamKey = $"channel:{channelId}:messages";

            // Get messages after the specified stream ID
            var entries = await db.StreamRangeAsync(streamKey, $"({streamId}", "+");

            var messages = new List<Message>();
            foreach (var entry in entries)
            {
                var message = new Message
                {
                    Id = entry.Id,
                    ChannelId = entry.Values.FirstOrDefault(v => v.Name == "channelId").Value,
                    UserId = entry.Values.FirstOrDefault(v => v.Name == "userId").Value,
                    Nickname = entry.Values.FirstOrDefault(v => v.Name == "nickname").Value,
                    Content = entry.Values.FirstOrDefault(v => v.Name == "content").Value,
                    Type = Enum.Parse<MessageType>(entry.Values.FirstOrDefault(v => v.Name == "type").Value),
                    Timestamp = DateTime.Parse(entry.Values.FirstOrDefault(v => v.Name == "timestamp").Value)
                };
                messages.Add(message);
            }

            return messages;
        }
        catch (RedisException ex)
        {
            return Error.Failure($"Redis operation failed: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure($"Database operation failed: {ex.Message}");
        }
    }
}