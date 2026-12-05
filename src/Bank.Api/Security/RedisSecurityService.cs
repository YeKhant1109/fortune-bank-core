using StackExchange.Redis;

namespace Bank.Api.Security;

public sealed class RedisSecurityService(IConnectionMultiplexer redis)
{
    private IDatabase Db => redis.GetDatabase();

    public async Task<bool> IsRateLimitAllowedAsync(string bucketKey, int maxRequests, TimeSpan window)
    {
        var fullKey = $"ftb:rl:{bucketKey}";
        var count = await Db.StringIncrementAsync(fullKey);
        if (count == 1)
            await Db.KeyExpireAsync(fullKey, window);

        return count <= maxRequests;
    }

    public async Task<bool> IsLockedOutAsync(string scope, string identifier)
    {
        var count = await Db.StringGetAsync($"ftb:fail:{scope}:{identifier}");
        return count.HasValue && (long)count >= 5;
    }

    public async Task RecordFailureAsync(string scope, string identifier)
    {
        var key = $"ftb:fail:{scope}:{identifier}";
        var count = await Db.StringIncrementAsync(key);
        if (count == 1)
            await Db.KeyExpireAsync(key, TimeSpan.FromMinutes(5));
    }

    public Task ClearFailuresAsync(string scope, string identifier) =>
        Db.KeyDeleteAsync($"ftb:fail:{scope}:{identifier}");

    public async Task RevokeTokenAsync(string jti, DateTimeOffset expiresAtUtc)
    {
        var ttl = expiresAtUtc - DateTimeOffset.UtcNow;
        if (ttl <= TimeSpan.Zero) ttl = TimeSpan.FromMinutes(1);
        await Db.StringSetAsync($"ftb:revoked:{jti}", "1", ttl);
    }

    public Task<bool> IsTokenRevokedAsync(string jti) =>
        Db.KeyExistsAsync($"ftb:revoked:{jti}");
}