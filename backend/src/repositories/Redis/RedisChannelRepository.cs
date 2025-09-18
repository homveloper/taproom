using StackExchange.Redis;
using System.Text.Json;
using ErrorOr;
using Taproom.Models;

namespace Taproom.Repositories.Redis;

public class RedisChannelRepository : IChannelRepository
{
    private readonly IRedisConnectionFactory _connectionFactory;

    public RedisChannelRepository(IRedisConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<ErrorOr<Channel>> CreateChannelAsync(Channel channel)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();

            // Store channel info
            var infoKey = $"channel:{channel.Id}:info";
            await db.HashSetAsync(infoKey, new HashEntry[]
            {
                new("id", channel.Id),
                new("name", channel.Name),
                new("description", channel.Description ?? ""),
                new("createdAt", channel.CreatedAt.ToString("O")),
                new("lastActivityAt", channel.LastActivityAt.ToString("O"))
            });

            // Add to channel list
            await db.SetAddAsync("channels:all", channel.Id);

            // Initialize empty user set
            var usersKey = $"channel:{channel.Id}:users";
            await db.KeyDeleteAsync(usersKey); // Ensure clean start

            return channel;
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

    public async Task<ErrorOr<Channel?>> GetChannelAsync(string channelId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var infoKey = $"channel:{channelId}:info";

            var channelInfo = await db.HashGetAllAsync(infoKey);
            if (!channelInfo.Any())
                return (Channel?)null;

            // Get active users
            var usersKey = $"channel:{channelId}:users";
            var activeUsers = await db.SetMembersAsync(usersKey);

            var channel = new Channel
            {
                Id = channelInfo.First(h => h.Name == "id").Value!,
                Name = channelInfo.First(h => h.Name == "name").Value!,
                Description = channelInfo.FirstOrDefault(h => h.Name == "description").Value,
                CreatedAt = DateTime.Parse(channelInfo.First(h => h.Name == "createdAt").Value!),
                LastActivityAt = DateTime.Parse(channelInfo.First(h => h.Name == "lastActivityAt").Value!),
                ActiveUsers = activeUsers.Select(u => u.ToString()).ToHashSet()
            };

            return channel;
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

    public async Task<ErrorOr<IEnumerable<Channel>>> GetAllChannelsAsync()
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var channelIds = await db.SetMembersAsync("channels:all");

            var channels = new List<Channel>();
            foreach (var channelId in channelIds)
            {
                var channelResult = await GetChannelAsync(channelId!);
                if (channelResult.IsError)
                    return channelResult.Errors;

                if (channelResult.Value != null)
                {
                    channels.Add(channelResult.Value);
                }
            }

            // Sort by last activity
            var sortedChannels = channels.OrderByDescending(c => c.LastActivityAt).ToList();
            return sortedChannels;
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

    public async Task<ErrorOr<Success>> UpdateChannelAsync(Channel channel)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var infoKey = $"channel:{channel.Id}:info";

            await db.HashSetAsync(infoKey, new HashEntry[]
            {
                new("name", channel.Name),
                new("description", channel.Description ?? ""),
                new("lastActivityAt", channel.LastActivityAt.ToString("O"))
            });

            return new Success();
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

    public async Task<ErrorOr<Success>> DeleteChannelAsync(string channelId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();

            // Remove from channel list
            await db.SetRemoveAsync("channels:all", channelId);

            // Delete channel info and users
            await db.KeyDeleteAsync($"channel:{channelId}:info");
            await db.KeyDeleteAsync($"channel:{channelId}:users");
            await db.KeyDeleteAsync($"channel:{channelId}:messages");

            return new Success();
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

    public async Task<ErrorOr<bool>> AddUserToChannelAsync(string channelId, string userId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var usersKey = $"channel:{channelId}:users";

            return await db.SetAddAsync(usersKey, userId);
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

    public async Task<ErrorOr<bool>> RemoveUserFromChannelAsync(string channelId, string userId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var usersKey = $"channel:{channelId}:users";

            return await db.SetRemoveAsync(usersKey, userId);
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

    public async Task<ErrorOr<bool>> ChannelExistsAsync(string channelId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            return await db.SetContainsAsync("channels:all", channelId);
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

    public async Task<ErrorOr<Success>> UpdateLastActivityAsync(string channelId, DateTime lastActivityAt)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var infoKey = $"channel:{channelId}:info";

            await db.HashSetAsync(infoKey, "lastActivityAt", lastActivityAt.ToString("O"));

            return new Success();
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