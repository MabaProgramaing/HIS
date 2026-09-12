using System.Text;
using System.Threading.RateLimiting;
using GreenLand.API.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// The credential limits, exercised on the limiters themselves rather than through a server: the
/// numbers that matter -- the eleventh attempt from one IP, the sixth against one username -- are
/// properties of the partition and its options, and those are what these pin.
/// </summary>
public class CredentialRateLimitingTests
{
    private static HttpContext CredentialRequest(string ip, string? identifier)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse(ip);
        context.SetEndpoint(new Endpoint(
            _ => Task.CompletedTask,
            new EndpointMetadataCollection(new EnableRateLimitingAttribute(CredentialRateLimiting.PolicyName)),
            "login"));

        if (identifier is not null)
            context.Items[CredentialRateLimiting.IdentifierItemKey] = identifier;

        return context;
    }

    [Fact]
    public void TheEleventhAttemptFromOneIpInAMinute_IsRefused()
    {
        var partition = CredentialRateLimiting.PerIpPartition(CredentialRequest("10.0.0.1", "alice"));
        using var limiter = partition.Factory(partition.PartitionKey);

        for (var attempt = 1; attempt <= CredentialRateLimiting.PermitsPerIp; attempt++)
            Assert.True(limiter.AttemptAcquire().IsAcquired, $"attempt {attempt} should be allowed");

        Assert.False(limiter.AttemptAcquire().IsAcquired);
    }

    [Fact]
    public void TwoIps_HaveSeparateBuckets()
    {
        var first = CredentialRateLimiting.PerIpPartition(CredentialRequest("10.0.0.1", null));
        var second = CredentialRateLimiting.PerIpPartition(CredentialRequest("10.0.0.2", null));

        Assert.NotEqual(first.PartitionKey, second.PartitionKey);
    }

    [Fact]
    public void TheSixthAttemptAgainstOneIdentifier_IsRefused_WhateverTheIp()
    {
        using var limiter = CredentialRateLimiting.PerIdentifierLimiter();

        // Five different machines, one account: the per-IP bucket never fills, this one does.
        for (var attempt = 1; attempt <= CredentialRateLimiting.PermitsPerIdentifier; attempt++)
            Assert.True(limiter.AttemptAcquire(CredentialRequest($"10.0.0.{attempt}", "alice")).IsAcquired, $"attempt {attempt}");

        Assert.False(limiter.AttemptAcquire(CredentialRequest("10.0.0.99", "alice")).IsAcquired);
        // Another account is untouched.
        Assert.True(limiter.AttemptAcquire(CredentialRequest("10.0.0.99", "bob")).IsAcquired);
    }

    [Fact]
    public void RequestsThatAreNotCredentialAttempts_AreNotLimitedByIdentifier()
    {
        using var limiter = CredentialRateLimiting.PerIdentifierLimiter();

        var plain = new DefaultHttpContext();
        plain.Items[CredentialRateLimiting.IdentifierItemKey] = "alice";

        for (var attempt = 0; attempt < 50; attempt++)
            Assert.True(limiter.AttemptAcquire(plain).IsAcquired);
    }

    [Fact]
    public void ACredentialRequestWithNoIdentifier_IsOnlyLimitedPerIp()
    {
        using var limiter = CredentialRateLimiting.PerIdentifierLimiter();

        for (var attempt = 0; attempt < 50; attempt++)
            Assert.True(limiter.AttemptAcquire(CredentialRequest("10.0.0.1", null)).IsAcquired);
    }

    [Theory]
    [InlineData("""{"username":"Alice","password":"x"}""", "alice")]
    [InlineData("""{"Email":"Alice@Example.com"}""", "alice@example.com")]
    [InlineData("""{"mfaChallengeToken":"TOK","code":"123456"}""", "tok")]
    [InlineData("""{"challengeToken":"C1","assertionResponseJson":"{}"}""", "c1")]
    [InlineData("""{"token":"reset-1","newPassword":"x"}""", "reset-1")]
    [InlineData("""{"password":"x"}""", null)]
    [InlineData("""{"username":"   "}""", null)]
    [InlineData("not json", null)]
    [InlineData("", null)]
    [InlineData("""[1,2]""", null)]
    public void TheIdentifier_IsWhicheverCredentialFieldTheBodyCarries(string body, string? expected)
    {
        Assert.Equal(expected, CredentialRateLimiting.ExtractIdentifier(body));
    }

    [Fact]
    public async Task TheMiddleware_LeavesTheBodyReadableForModelBinding()
    {
        var context = CredentialRequest("10.0.0.1", null);
        var payload = Encoding.UTF8.GetBytes("""{"username":"Alice","password":"pw"}""");
        context.Request.Body = new MemoryStream(payload);
        context.Request.ContentLength = payload.Length;

        var reachedNext = false;
        var middleware = new CredentialIdentifierMiddleware(_ => { reachedNext = true; return Task.CompletedTask; });

        await middleware.InvokeAsync(context);

        Assert.True(reachedNext);
        Assert.Equal("alice", context.Items[CredentialRateLimiting.IdentifierItemKey]);

        using var reader = new StreamReader(context.Request.Body);
        Assert.Equal("""{"username":"Alice","password":"pw"}""", await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task ARefusal_Is429WithARetryAfterTheClientCanWaitOn()
    {
        var context = new DefaultHttpContext();
        var partition = CredentialRateLimiting.PerIpPartition(CredentialRequest("10.0.0.1", null));
        using var limiter = partition.Factory(partition.PartitionKey);

        RateLimitLease refused;
        do
        {
            refused = limiter.AttemptAcquire();
        }
        while (refused.IsAcquired);

        await CredentialRateLimiting.OnRejected(new OnRejectedContext { HttpContext = context, Lease = refused }, CancellationToken.None);

        Assert.Equal(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
        // A sliding-window lease refused outright carries no retry-after of its own, so the header
        // falls back to the window: never absent, never zero.
        var retryAfter = int.Parse(context.Response.Headers.RetryAfter.ToString());
        Assert.InRange(retryAfter, 1, 60);
    }
}
