using ErrorOr;
using StackExchange.Redis;
using System.Text.Json;
using Taproom.Models;

namespace Taproom.Repositories.Redis;

public class RedisRateLimitRepository : IRateLimitRepository
{
    private readonly IRedisConnectionFactory _connectionFactory;
    private readonly int _maxTokens = 5; // Max tokens (messages per window)
    private readonly TimeSpan _windowSize = TimeSpan.FromSeconds(10); // 10-second window

    public RedisRateLimitRepository(IRedisConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<ErrorOr<RateLimitInfo>> GetRateLimitInfoAsync(string userId)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var rateLimitKey = $"ratelimit:{userId}";

            var rateLimitData = await db.HashGetAllAsync(rateLimitKey);
            if (!rateLimitData.Any())
            {
                // Initialize new rate limit info
                var newRateLimit = new RateLimitInfo
                {
                    UserId = userId,
                    TokenCount = _maxTokens,
                    LastRefill = DateTime.UtcNow,
                    RecentMessages = new List<DateTime>(),
                    DuplicateCount = new Dictionary<string, int>()
                };

                var updateResult = await UpdateRateLimitInfoAsync(newRateLimit);
                if (updateResult.IsError)
                {
                    return updateResult.Errors;
                }
                return newRateLimit;
            }

            var rateLimitInfo = new RateLimitInfo
            {
                UserId = userId,
                TokenCount = (int)rateLimitData.First(h => h.Name == "tokenCount").Value,
                LastRefill = DateTime.Parse(rateLimitData.First(h => h.Name == "lastRefill").Value),
                RecentMessages = JsonSerializer.Deserialize<List<DateTime>>(rateLimitData.FirstOrDefault(h => h.Name == "recentMessages").Value) ?? new List<DateTime>(),
                DuplicateCount = JsonSerializer.Deserialize<Dictionary<string, int>>(rateLimitData.FirstOrDefault(h => h.Name == "duplicateCount").Value) ?? new Dictionary<string, int>()
            };

            return rateLimitInfo;
        }
        catch (RedisException ex)
        {
            return Error.Failure("RateLimit.GetInfoFailed", $"Failed to get rate limit info from Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("RateLimit.GetInfoFailed", $"Failed to get rate limit info: {ex.Message}");
        }
    }

    public async Task<ErrorOr<Success>> UpdateRateLimitInfoAsync(RateLimitInfo rateLimitInfo)
    {
        try
        {
            var db = _connectionFactory.GetDatabase();
            var rateLimitKey = $"ratelimit:{rateLimitInfo.UserId}";

            await db.HashSetAsync(rateLimitKey, new HashEntry[]
            {
                new("tokenCount", rateLimitInfo.TokenCount),
                new("lastRefill", rateLimitInfo.LastRefill.ToString("O")),
                new("recentMessages", JsonSerializer.Serialize(rateLimitInfo.RecentMessages)),
                new("duplicateCount", JsonSerializer.Serialize(rateLimitInfo.DuplicateCount))
            });

            // Set TTL for cleanup (24 hours)
            await db.KeyExpireAsync(rateLimitKey, TimeSpan.FromHours(24));

            return new Success();
        }
        catch (RedisException ex)
        {
            return Error.Failure("RateLimit.UpdateInfoFailed", $"Failed to update rate limit info in Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("RateLimit.UpdateInfoFailed", $"Failed to update rate limit info: {ex.Message}");
        }
    }

    public async Task<ErrorOr<bool>> IsRateLimitedAsync(string userId)
    {
        try
        {
            return false;

            var rateLimitInfoResult = await GetRateLimitInfoAsync(userId);
            if (rateLimitInfoResult.IsError)
            {
                return rateLimitInfoResult.Errors;
            }

            // Refill tokens if necessary
            var now = DateTime.UtcNow;
            if (now - rateLimitInfoResult.Value.LastRefill >= _windowSize)
            {
                var refillResult = await RefillTokensAsync(userId);
                if (refillResult.IsError)
                {
                    return refillResult.Errors;
                }
                rateLimitInfoResult = await GetRateLimitInfoAsync(userId);
                if (rateLimitInfoResult.IsError)
                {
                    return rateLimitInfoResult.Errors;
                }
            }

            return rateLimitInfoResult.Value.TokenCount <= 0;
        }
        catch (Exception ex)
        {
            return Error.Failure("RateLimit.IsRateLimitedFailed", $"Failed to check rate limit: {ex.Message}");
        }
    }

    public async Task<ErrorOr<bool>> ConsumeTokenAsync(string userId)
    {
        try
        {
            var rateLimitInfoResult = await GetRateLimitInfoAsync(userId);
            if (rateLimitInfoResult.IsError)
            {
                return rateLimitInfoResult.Errors;
            }

            var rateLimitInfo = rateLimitInfoResult.Value;

            // Refill tokens if necessary
            var now = DateTime.UtcNow;
            if (now - rateLimitInfo.LastRefill >= _windowSize)
            {
                var refillResult = await RefillTokensAsync(userId);
                if (refillResult.IsError)
                {
                    return refillResult.Errors;
                }
                rateLimitInfoResult = await GetRateLimitInfoAsync(userId);
                if (rateLimitInfoResult.IsError)
                {
                    return rateLimitInfoResult.Errors;
                }
                rateLimitInfo = rateLimitInfoResult.Value;
            }

            if (rateLimitInfo.TokenCount <= 0)
                return false;

            // Consume token
            rateLimitInfo.TokenCount--;
            rateLimitInfo.RecentMessages.Add(now);

            // Keep only recent messages within window
            rateLimitInfo.RecentMessages = rateLimitInfo.RecentMessages
                .Where(ts => now - ts <= _windowSize)
                .ToList();

            var updateResult = await UpdateRateLimitInfoAsync(rateLimitInfo);
            if (updateResult.IsError)
            {
                return updateResult.Errors;
            }
            return true;
        }
        catch (RedisException ex)
        {
            return Error.Failure("RateLimit.ConsumeTokenFailed", $"Failed to consume token in Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("RateLimit.ConsumeTokenFailed", $"Failed to consume token: {ex.Message}");
        }
    }

    public async Task<ErrorOr<Success>> RefillTokensAsync(string userId)
    {
        try
        {
            var rateLimitInfoResult = await GetRateLimitInfoAsync(userId);
            if (rateLimitInfoResult.IsError)
            {
                return rateLimitInfoResult.Errors;
            }

            var rateLimitInfo = rateLimitInfoResult.Value;
            var now = DateTime.UtcNow;

            // Calculate refill amount based on elapsed time
            var elapsedWindows = (int)((now - rateLimitInfo.LastRefill) / _windowSize);
            if (elapsedWindows > 0)
            {
                rateLimitInfo.TokenCount = Math.Min(_maxTokens, rateLimitInfo.TokenCount + elapsedWindows * _maxTokens);
                rateLimitInfo.LastRefill = now;

                // Clean up old messages
                rateLimitInfo.RecentMessages = rateLimitInfo.RecentMessages
                    .Where(ts => now - ts <= _windowSize)
                    .ToList();

                var updateResult = await UpdateRateLimitInfoAsync(rateLimitInfo);
                if (updateResult.IsError)
                {
                    return updateResult.Errors;
                }
            }

            return new Success();
        }
        catch (RedisException ex)
        {
            return Error.Failure("RateLimit.RefillTokensFailed", $"Failed to refill tokens in Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("RateLimit.RefillTokensFailed", $"Failed to refill tokens: {ex.Message}");
        }
    }

    public async Task<ErrorOr<Success>> IncrementDuplicateCountAsync(string userId, string content)
    {
        try
        {
            var rateLimitInfoResult = await GetRateLimitInfoAsync(userId);
            if (rateLimitInfoResult.IsError)
            {
                return rateLimitInfoResult.Errors;
            }

            var rateLimitInfo = rateLimitInfoResult.Value;

            if (!rateLimitInfo.DuplicateCount.ContainsKey(content))
            {
                rateLimitInfo.DuplicateCount[content] = 0;
            }

            rateLimitInfo.DuplicateCount[content]++;

            // Clean up old entries (keep only recent ones)
            var cutoff = DateTime.UtcNow - TimeSpan.FromMinutes(60);
            if (rateLimitInfo.DuplicateCount.Count > 50) // Arbitrary limit to prevent memory issues
            {
                // Keep only the most frequent duplicates
                var topDuplicates = rateLimitInfo.DuplicateCount
                    .OrderByDescending(kv => kv.Value)
                    .Take(25)
                    .ToDictionary(kv => kv.Key, kv => kv.Value);
                rateLimitInfo.DuplicateCount = topDuplicates;
            }

            var updateResult = await UpdateRateLimitInfoAsync(rateLimitInfo);
            if (updateResult.IsError)
            {
                return updateResult.Errors;
            }

            return new Success();
        }
        catch (RedisException ex)
        {
            return Error.Failure("RateLimit.IncrementDuplicateFailed", $"Failed to increment duplicate count in Redis: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Error.Failure("RateLimit.IncrementDuplicateFailed", $"Failed to increment duplicate count: {ex.Message}");
        }
    }

    public async Task<ErrorOr<bool>> IsDuplicateMessageAsync(string userId, string content, int threshold = 3)
    {
        try
        {
            var rateLimitInfoResult = await GetRateLimitInfoAsync(userId);
            if (rateLimitInfoResult.IsError)
            {
                return rateLimitInfoResult.Errors;
            }

            var rateLimitInfo = rateLimitInfoResult.Value;

            return rateLimitInfo.DuplicateCount.TryGetValue(content, out var count) && count >= threshold;
        }
        catch (Exception ex)
        {
            return Error.Failure("RateLimit.IsDuplicateFailed", $"Failed to check duplicate message: {ex.Message}");
        }
    }
}