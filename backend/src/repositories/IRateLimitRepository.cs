using ErrorOr;
using Taproom.Models;

namespace Taproom.Repositories;

public interface IRateLimitRepository
{
    Task<ErrorOr<RateLimitInfo>> GetRateLimitInfoAsync(string userId);
    Task<ErrorOr<Success>> UpdateRateLimitInfoAsync(RateLimitInfo rateLimitInfo);
    Task<ErrorOr<bool>> IsRateLimitedAsync(string userId);
    Task<ErrorOr<bool>> ConsumeTokenAsync(string userId);
    Task<ErrorOr<Success>> RefillTokensAsync(string userId);
    Task<ErrorOr<Success>> IncrementDuplicateCountAsync(string userId, string content);
    Task<ErrorOr<bool>> IsDuplicateMessageAsync(string userId, string content, int threshold = 3);
}