using System.Text.RegularExpressions;
using ErrorOr;
using Taproom.Models;
using Taproom.Repositories;

namespace Taproom.Services;

public interface IUserSessionService
{
    Task<ErrorOr<UserSession>> CreateOrUpdateSessionAsync(string nickname, string? existingSessionId = null);
    Task<ErrorOr<UserSession>> GetSessionAsync(string sessionId);
    Task<ErrorOr<UserSession>> ValidateSessionAsync(string sessionId);
    Task<ErrorOr<Success>> UpdateSessionActivityAsync(string sessionId, string? connectionId = null);
    Task<ErrorOr<Success>> DisconnectSessionAsync(string sessionId);
    Task<ErrorOr<bool>> IsValidNickname(string nickname);
}

public class UserSessionService : IUserSessionService
{
    private readonly IUserSessionRepository _sessionRepository;
    private static readonly Regex NicknameRegex = new(@"^[a-zA-Z0-9\s]+$", RegexOptions.Compiled);

    public UserSessionService(IUserSessionRepository sessionRepository)
    {
        _sessionRepository = sessionRepository;
    }

    public async Task<ErrorOr<UserSession>> CreateOrUpdateSessionAsync(string nickname, string? existingSessionId = null)
    {
        // Validate nickname
        var nicknameValidResult = await IsValidNickname(nickname);
        if (nicknameValidResult.IsError)
            return nicknameValidResult.Errors;

        if (!nicknameValidResult.Value)
            return Error.Validation("Nickname.Invalid", "Invalid nickname format");

        UserSession session;

        if (!string.IsNullOrEmpty(existingSessionId))
        {
            // Try to update existing session
            var existingSessionResult = await _sessionRepository.GetSessionAsync(existingSessionId);
            if (existingSessionResult.IsError)
                return existingSessionResult.Errors;

            var existingSession = existingSessionResult.Value;
            if (existingSession != null)
            {
                existingSession.Nickname = nickname;
                existingSession.LastSeenAt = DateTime.UtcNow;
                var updateResult = await _sessionRepository.UpdateSessionAsync(existingSession);
                if (updateResult.IsError)
                    return updateResult.Errors;
                return existingSession;
            }
        }

        // Create new session
        session = new UserSession
        {
            Id = Guid.NewGuid().ToString(),
            Nickname = nickname,
            CurrentChannelId = null,
            ConnectedAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
            LastSeenStreamId = null,
            ConnectionId = null
        };

        var createResult = await _sessionRepository.CreateSessionAsync(session);
        if (createResult.IsError)
            return createResult.Errors;

        return createResult.Value;
    }

    public async Task<ErrorOr<UserSession>> GetSessionAsync(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return Error.Validation("SessionId.Required", "Session ID is required");

        var result = await _sessionRepository.GetSessionAsync(sessionId);
        if (result.IsError)
            return result.Errors;

        if (result.Value == null)
            return Error.NotFound("Session.NotFound", "Session not found");

        return result.Value;
    }

    public async Task<ErrorOr<UserSession>> ValidateSessionAsync(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return Error.Validation("SessionId.Required", "Session ID is required");

        var sessionResult = await _sessionRepository.GetSessionAsync(sessionId);
        if (sessionResult.IsError)
            return sessionResult.Errors;

        var session = sessionResult.Value;
        if (session == null)
            return Error.NotFound("Session.NotFound", "Session not found");

        // Update last seen
        var updateResult = await _sessionRepository.UpdateLastSeenAsync(sessionId, DateTime.UtcNow);
        if (updateResult.IsError)
            return updateResult.Errors;

        return session;
    }

    public async Task<ErrorOr<Success>> UpdateSessionActivityAsync(string sessionId, string? connectionId = null)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return Error.Validation("SessionId.Required", "Session ID is required");

        var sessionResult = await _sessionRepository.GetSessionAsync(sessionId);
        if (sessionResult.IsError)
            return sessionResult.Errors;

        var session = sessionResult.Value;
        if (session == null)
            return Error.NotFound("Session.NotFound", "Session not found");

        session.LastSeenAt = DateTime.UtcNow;
        if (connectionId != null)
        {
            session.ConnectionId = connectionId;
        }

        var updateResult = await _sessionRepository.UpdateSessionAsync(session);
        if (updateResult.IsError)
            return updateResult.Errors;

        return new Success();
    }

    public async Task<ErrorOr<Success>> DisconnectSessionAsync(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return Error.Validation("SessionId.Required", "Session ID is required");

        var sessionResult = await _sessionRepository.GetSessionAsync(sessionId);
        if (sessionResult.IsError)
            return sessionResult.Errors;

        var session = sessionResult.Value;
        if (session == null)
            return Error.NotFound("Session.NotFound", "Session not found");

        // Clear connection ID but keep session active
        session.ConnectionId = null;
        session.LastSeenAt = DateTime.UtcNow;

        var updateResult = await _sessionRepository.UpdateSessionAsync(session);
        if (updateResult.IsError)
            return updateResult.Errors;

        return new Success();
    }

    public Task<ErrorOr<bool>> IsValidNickname(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname))
            return Task.FromResult<ErrorOr<bool>>(false);

        if (nickname.Length < 1 || nickname.Length > 50)
            return Task.FromResult<ErrorOr<bool>>(false);

        if (!NicknameRegex.IsMatch(nickname))
            return Task.FromResult<ErrorOr<bool>>(false);

        return Task.FromResult<ErrorOr<bool>>(true);
    }
}