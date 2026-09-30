using System.Security.Claims;
using GreenLand.API.Authentication;
using GreenLand.API.Middleware;
using Microsoft.AspNetCore.Http;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// One client application's allowance is shared by all of its keys, resets each minute, never touches another application,
/// and never touches a person signed in with a token.
/// </summary>
public class ApiKeyRateLimitTests
{
    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private static readonly DateTimeOffset Start = new(2026, 9, 21, 12, 0, 10, TimeSpan.Zero);

    // ------------------------------------------------------------------ the limiter

    [Fact]
    public void UpToTheLimit_IsAllowed_ThenRefused_WithTheSecondsLeftInTheWindow()
    {
        var time = new ManualTime(Start);
        var limiter = new ApiKeyRateLimiter(time);
        var app = Guid.NewGuid();

        for (var i = 0; i < 3; i++)
            Assert.True(limiter.TryAcquire(app, 3).Allowed);

        var refused = limiter.TryAcquire(app, 3);

        Assert.False(refused.Allowed);
        Assert.Equal(50, refused.RetryAfterSeconds);
    }

    [Fact]
    public void TheAllowance_ResetsWhenTheMinuteRollsOver()
    {
        var time = new ManualTime(Start);
        var limiter = new ApiKeyRateLimiter(time);
        var app = Guid.NewGuid();
        limiter.TryAcquire(app, 1);
        Assert.False(limiter.TryAcquire(app, 1).Allowed);

        time.Advance(TimeSpan.FromSeconds(51));

        Assert.True(limiter.TryAcquire(app, 1).Allowed);
    }

    [Fact]
    public void ApplicationsAreCountedSeparately()
    {
        var limiter = new ApiKeyRateLimiter(new ManualTime(Start));
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        limiter.TryAcquire(a, 1);

        Assert.False(limiter.TryAcquire(a, 1).Allowed);
        Assert.True(limiter.TryAcquire(b, 1).Allowed);
    }

    [Fact]
    public async Task ManyCallersAtOnce_NeverGetMoreThanTheLimit()
    {
        var limiter = new ApiKeyRateLimiter(new ManualTime(Start));
        var app = Guid.NewGuid();

        var results = await Task.WhenAll(Enumerable.Range(0, 500).Select(_ => Task.Run(() => limiter.TryAcquire(app, 100).Allowed)));

        Assert.Equal(100, results.Count(allowed => allowed));
    }

    // ------------------------------------------------------------------ the middleware

    private static async Task<(bool ReachedNext, int Status, string? RetryAfter)> Call(
        ApiKeyRateLimiter limiter, Guid applicationId, int? ownLimit, bool viaApiKey = true)
    {
        var reached = false;
        var http = new DefaultHttpContext();
        http.Response.Body = new MemoryStream();

        var claims = new List<Claim> { new(ClaimTypes.Name, "someone") };

        if (viaApiKey)
        {
            claims.Add(new Claim(ApiKeyAuthenticationDefaults.AuthMethodClaim, ApiKeyAuthenticationDefaults.AuthMethodValue));
            claims.Add(new Claim(ApiKeyAuthenticationDefaults.ClientApplicationClaim, applicationId.ToString()));

            if (ownLimit is { } limit)
                claims.Add(new Claim(ApiKeyAuthenticationDefaults.RateLimitClaim, limit.ToString()));
        }

        http.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));

        await new ApiKeyRateLimitMiddleware(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        }, limiter).InvokeAsync(http);

        return (reached, http.Response.StatusCode, http.Response.Headers.RetryAfter.ToString());
    }

    [Fact]
    public async Task AnApplicationOverItsOwnLimit_Gets429WithRetryAfter_AndNeverReachesTheEndpoint()
    {
        var limiter = new ApiKeyRateLimiter(new ManualTime(Start));
        var app = Guid.NewGuid();

        Assert.True((await Call(limiter, app, 2)).ReachedNext);
        Assert.True((await Call(limiter, app, 2)).ReachedNext);

        var (reached, status, retryAfter) = await Call(limiter, app, 2);

        Assert.False(reached);
        Assert.Equal(StatusCodes.Status429TooManyRequests, status);
        Assert.Equal("50", retryAfter);
    }

    [Fact]
    public async Task WithNoLimitOfItsOwn_TheServerDefaultApplies()
    {
        var limiter = new ApiKeyRateLimiter(new ManualTime(Start));
        var app = Guid.NewGuid();

        for (var i = 0; i < ApiKeyRateLimiter.DefaultPerMinute; i++)
            Assert.True((await Call(limiter, app, null)).ReachedNext);

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await Call(limiter, app, null)).Status);
    }

    [Fact]
    public async Task APersonSignedInWithAToken_IsNeverLimited()
    {
        var limiter = new ApiKeyRateLimiter(new ManualTime(Start));

        for (var i = 0; i < ApiKeyRateLimiter.DefaultPerMinute + 50; i++)
            Assert.True((await Call(limiter, Guid.NewGuid(), 1, viaApiKey: false)).ReachedNext);
    }
}
