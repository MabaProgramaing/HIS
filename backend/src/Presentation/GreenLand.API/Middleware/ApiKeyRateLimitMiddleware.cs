using System.Collections.Concurrent;
using System.Globalization;
using GreenLand.API.Authentication;

namespace GreenLand.API.Middleware;

public readonly record struct RateLimitDecision(bool Allowed, int RetryAfterSeconds);

/// <summary>
/// A fixed one-minute window per client application, shared by all of its keys, so one runaway integration cannot starve
/// everyone else and rotating keys does not reset the count. Held in memory: with several API instances each has its own
/// window, so the effective ceiling is the limit times the number of instances -- a guard against runaway clients, not a quota.
/// </summary>
public sealed class ApiKeyRateLimiter(TimeProvider timeProvider)
{
    /// <summary>Applied to an application with no limit of its own.</summary>
    public const int DefaultPerMinute = 600;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private sealed class Counter
    {
        public long WindowStartTicks;
        public int Count;
    }

    private readonly ConcurrentDictionary<Guid, Counter> _counters = new();

    public RateLimitDecision TryAcquire(Guid applicationId, int limitPerMinute)
    {
        var now = timeProvider.GetUtcNow();
        var windowStart = now.UtcTicks - (now.UtcTicks % Window.Ticks);
        var counter = _counters.GetOrAdd(applicationId, _ => new Counter { WindowStartTicks = windowStart });

        RateLimitDecision decision;

        lock (counter)
        {
            if (counter.WindowStartTicks != windowStart)
            {
                counter.WindowStartTicks = windowStart;
                counter.Count = 0;
            }

            if (counter.Count < limitPerMinute)
            {
                counter.Count++;
                decision = new RateLimitDecision(true, 0);
            }
            else
            {
                var secondsLeft = (int)Math.Ceiling(TimeSpan.FromTicks(windowStart + Window.Ticks - now.UtcTicks).TotalSeconds);
                decision = new RateLimitDecision(false, Math.Max(1, secondsLeft));
            }
        }

        if (_counters.Count > 5_000)
            Purge(windowStart);

        return decision;
    }

    /// <summary>Drops applications idle since an earlier window, so the table cannot grow without bound.</summary>
    private void Purge(long currentWindowStart)
    {
        foreach (var (id, counter) in _counters)
        {
            if (counter.WindowStartTicks < currentWindowStart)
                _counters.TryRemove(id, out _);
        }
    }
}

/// <summary>Refuses (429) an API-key request once its application has used its minute's allowance. People signed in are untouched.</summary>
public sealed class ApiKeyRateLimitMiddleware(RequestDelegate next, ApiKeyRateLimiter limiter)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var principal = context.User;

        if (principal.FindFirst(ApiKeyAuthenticationDefaults.AuthMethodClaim)?.Value == ApiKeyAuthenticationDefaults.AuthMethodValue
            && Guid.TryParse(principal.FindFirst(ApiKeyAuthenticationDefaults.ClientApplicationClaim)?.Value, out var applicationId))
        {
            var limit = int.TryParse(principal.FindFirst(ApiKeyAuthenticationDefaults.RateLimitClaim)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var own) && own > 0
                ? own
                : ApiKeyRateLimiter.DefaultPerMinute;

            var decision = limiter.TryAcquire(applicationId, limit);

            if (!decision.Allowed)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.Headers.RetryAfter = decision.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
                await context.Response.WriteAsJsonAsync(new
                {
                    type = "https://tools.ietf.org/html/rfc6585#section-4",
                    title = "Auth.ApiKeyRateLimited",
                    status = 429,
                    detail = $"This application has used its {limit} requests a minute. Try again in {decision.RetryAfterSeconds} second(s).",
                });

                return;
            }
        }

        await next(context);
    }
}
