using ErrorOr;
using Taproom.Models;

namespace Taproom.Repositories;

public interface IUserSessionRepository
{
    Task<ErrorOr<UserSession>> CreateSessionAsync(UserSession session);
    Task<ErrorOr<UserSession?>> GetSessionAsync(string sessionId);
    Task<ErrorOr<Success>> UpdateSessionAsync(UserSession session);
    Task<ErrorOr<Success>> DeleteSessionAsync(string sessionId);
    Task<ErrorOr<bool>> SessionExistsAsync(string sessionId);
    Task<ErrorOr<Success>> UpdateLastSeenAsync(string sessionId, DateTime lastSeenAt, string? lastSeenStreamId = null);
    Task<ErrorOr<Success>> UpdateSessionActivityAsync(string sessionId, DateTime lastSeenAt, string? connectionId = null);
    Task<ErrorOr<IEnumerable<UserSession>>> GetActiveSessionsAsync();
}