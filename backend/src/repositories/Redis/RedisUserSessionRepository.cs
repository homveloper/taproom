using ErrorOr;
using StackExchange.Redis;
using Taproom.Models;

namespace Taproom.Repositories.Redis;

public class RedisUserSessionRepository : IUserSessionRepository
{
    private readonly IRedisConnectionFactory _connectionFactory;

    public RedisUserSessionRepository(IRedisConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<ErrorOr<UserSession>> CreateSessionAsync(UserSession session)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var sessionKey = $"session:{session.Id}";

            await db.HashSetAsync(sessionKey, new HashEntry[]
            {
                new("id", session.Id),
                new("nickname", session.Nickname),
                new("currentChannelId", session.CurrentChannelId ?? ""),
                new("connectedAt", session.ConnectedAt.ToString("O")),
                new("lastSeenAt", session.LastSeenAt.ToString("O")),
                new("lastSeenStreamId", session.LastSeenStreamId ?? ""),
                new("connectionId", session.ConnectionId ?? "")
            });

            // Add to active sessions
            await db.SetAddAsync("sessions:active", session.Id);

            // Set expiration (24 hours)
            await db.KeyExpireAsync(sessionKey, TimeSpan.FromHours(24));

            return session;
        }
        catch (RedisException ex)
        {
            return Error.Failure("UserSession.CreateFailed", $"Failed to create session in Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("UserSession.CreateFailed", $"Failed to create session: {ex.Message}");
        }
    }

    public async Task<ErrorOr<UserSession?>> GetSessionAsync(string sessionId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var sessionKey = $"session:{sessionId}";

            var sessionData = await db.HashGetAllAsync(sessionKey);
            if (!sessionData.Any())
                return (UserSession?)null;

            var session = new UserSession
            {
                Id = sessionData.First(h => h.Name == "id").Value,
                Nickname = sessionData.First(h => h.Name == "nickname").Value,
                CurrentChannelId = sessionData.FirstOrDefault(h => h.Name == "currentChannelId").Value,
                ConnectedAt = DateTime.Parse(sessionData.First(h => h.Name == "connectedAt").Value),
                LastSeenAt = DateTime.Parse(sessionData.First(h => h.Name == "lastSeenAt").Value),
                LastSeenStreamId = sessionData.FirstOrDefault(h => h.Name == "lastSeenStreamId").Value,
                ConnectionId = sessionData.FirstOrDefault(h => h.Name == "connectionId").Value
            };

            // Handle empty strings as nulls
            session.CurrentChannelId = string.IsNullOrEmpty(session.CurrentChannelId) ? null : session.CurrentChannelId;
            session.LastSeenStreamId = string.IsNullOrEmpty(session.LastSeenStreamId) ? null : session.LastSeenStreamId;
            session.ConnectionId = string.IsNullOrEmpty(session.ConnectionId) ? null : session.ConnectionId;

            return session;
        }
        catch (RedisException ex)
        {
            return Error.Failure("UserSession.GetFailed", $"Failed to get session from Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("UserSession.GetFailed", $"Failed to get session: {ex.Message}");
        }
    }

    public async Task<ErrorOr<Success>> UpdateSessionAsync(UserSession session)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var sessionKey = $"session:{session.Id}";

            await db.HashSetAsync(sessionKey, new HashEntry[]
            {
                new("nickname", session.Nickname),
                new("currentChannelId", session.CurrentChannelId ?? ""),
                new("lastSeenAt", session.LastSeenAt.ToString("O")),
                new("lastSeenStreamId", session.LastSeenStreamId ?? ""),
                new("connectionId", session.ConnectionId ?? "")
            });

            // Refresh expiration
            await db.KeyExpireAsync(sessionKey, TimeSpan.FromHours(24));

            return new Success();
        }
        catch (RedisException ex)
        {
            return Error.Failure("UserSession.UpdateFailed", $"Failed to update session in Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("UserSession.UpdateFailed", $"Failed to update session: {ex.Message}");
        }
    }

    public async Task<ErrorOr<Success>> DeleteSessionAsync(string sessionId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var sessionKey = $"session:{sessionId}";

            // Remove from active sessions
            await db.SetRemoveAsync("sessions:active", sessionId);

            // Delete session data
            await db.KeyDeleteAsync(sessionKey);

            return new Success();
        }
        catch (RedisException ex)
        {
            return Error.Failure("UserSession.DeleteFailed", $"Failed to delete session from Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("UserSession.DeleteFailed", $"Failed to delete session: {ex.Message}");
        }
    }

    public async Task<ErrorOr<bool>> SessionExistsAsync(string sessionId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            return await db.SetContainsAsync("sessions:active", sessionId);
        }
        catch (RedisException ex)
        {
            return Error.Failure("UserSession.ExistsFailed", $"Failed to check session existence in Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("UserSession.ExistsFailed", $"Failed to check session existence: {ex.Message}");
        }
    }

    public async Task<ErrorOr<Success>> UpdateLastSeenAsync(string sessionId, DateTime lastSeenAt, string? lastSeenStreamId = null)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var sessionKey = $"session:{sessionId}";

            var updates = new List<HashEntry>
            {
                new("lastSeenAt", lastSeenAt.ToString("O"))
            };

            if (lastSeenStreamId != null)
            {
                updates.Add(new("lastSeenStreamId", lastSeenStreamId));
            }

            await db.HashSetAsync(sessionKey, updates.ToArray());

            // Refresh expiration
            await db.KeyExpireAsync(sessionKey, TimeSpan.FromHours(24));

            return new Success();
        }
        catch (RedisException ex)
        {
            return Error.Failure("UserSession.UpdateLastSeenFailed", $"Failed to update last seen in Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("UserSession.UpdateLastSeenFailed", $"Failed to update last seen: {ex.Message}");
        }
    }

    public async Task<ErrorOr<Success>> UpdateSessionActivityAsync(string sessionId, DateTime lastSeenAt, string? connectionId = null)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var sessionKey = $"session:{sessionId}";

            var updates = new List<HashEntry>
            {
                new("lastSeenAt", lastSeenAt.ToString("O"))
            };

            if (connectionId != null)
            {
                updates.Add(new("connectionId", connectionId));
            }

            await db.HashSetAsync(sessionKey, updates.ToArray());

            // Refresh expiration
            await db.KeyExpireAsync(sessionKey, TimeSpan.FromHours(24));

            return new Success();
        }
        catch (RedisException ex)
        {
            return Error.Failure("UserSession.UpdateActivityFailed", $"Failed to update session activity in Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("UserSession.UpdateActivityFailed", $"Failed to update session activity: {ex.Message}");
        }
    }

    public async Task<ErrorOr<IEnumerable<UserSession>>> GetActiveSessionsAsync()
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var activeSessionIds = await db.SetMembersAsync("sessions:active");

            var sessions = new List<UserSession>();
            foreach (var sessionId in activeSessionIds)
            {
                var sessionResult = await GetSessionAsync(sessionId);
                if (sessionResult.IsError)
                {
                    return sessionResult.Errors;
                }

                if (sessionResult.Value != null)
                {
                    sessions.Add(sessionResult.Value);
                }
            }

            return sessions;
        }
        catch (RedisException ex)
        {
            return Error.Failure("UserSession.GetActiveSessionsFailed", $"Failed to get active sessions from Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("UserSession.GetActiveSessionsFailed", $"Failed to get active sessions: {ex.Message}");
        }
    }
}