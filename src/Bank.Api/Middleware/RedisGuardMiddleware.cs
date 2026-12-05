using Bank.Api.Security;

namespace Bank.Api.Middleware;

public sealed class RedisGuardMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, RedisSecurityService redisSecurity)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        // 1. Tight rate limit on authentication & transfer routes; broader limit elsewhere
        var isSensitive = path.Contains("/auth/login") || path.Contains("/transfers");
        var limit = isSensitive ? 20 : 120;
        var bucket = isSensitive ? $"sensitive:{ip}:{path}" : $"general:{ip}";

        if (!await redisSecurity.IsRateLimitAllowedAsync(bucket, limit, TimeSpan.FromMinutes(1)))
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            await context.Response.WriteAsJsonAsync(new { error = "Too many requests. Please try again shortly." });
            return;
        }

        // 2. Reject revoked JWTs immediately after logout
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var jti = context.User.FindFirst("jti")?.Value;
            if (!string.IsNullOrWhiteSpace(jti) && await redisSecurity.IsTokenRevokedAsync(jti))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = "Session token has been revoked." });
                return;
            }
        }

        await next(context);
    }
}