using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Shared.Auth.Commands.RefreshAccessToken;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Auth;

public class RefreshAccessTokenCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeJwtTokenService _jwtTokenService = new();
    private readonly FakeAuditService _audit = new();

    private RefreshAccessTokenCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _jwtTokenService, _audit, NullLogger<RefreshAccessTokenCommandHandler>.Instance);

    private (AppUser User, string RawRefreshToken) SeedUserWithActiveRefreshToken()
    {
        var user = AppUser.Create(
            "alice", "hash", PersonName.Create("Test", "User"), ContactInfo.Create("alice@test.local"));

        _fixture.DbContext.AppUsers.Add(user);

        var rawToken = _jwtTokenService.GenerateRefreshToken();

        var token = RefreshToken.Create(
            user.Id, _jwtTokenService.HashRefreshToken(rawToken), DateTimeOffset.UtcNow.AddDays(7), "127.0.0.1");

        _fixture.DbContext.RefreshTokens.Add(token);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (user, rawToken);
    }

    [Fact]
    public async Task Handle_WithActiveToken_RotatesAndReturnsNewTokens()
    {
        var (user, rawToken) = SeedUserWithActiveRefreshToken();

        var result = await CreateHandler().Handle(new RefreshAccessTokenCommand(rawToken, "127.0.0.1"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(user.Id, result.Value.UserId);
        Assert.NotEqual(rawToken, result.Value.RefreshToken);

        var oldTokenHash = _jwtTokenService.HashRefreshToken(rawToken);
        var oldToken = await _fixture.DbContext.RefreshTokens.SingleAsync(t => t.TokenHash == oldTokenHash);
        Assert.False(oldToken.IsActive);
        Assert.NotNull(oldToken.ReplacedByTokenHash);
    }

    [Fact]
    public async Task Handle_WhenARotatedAwayTokenIsReplayed_RevokesTheWholeFamilyAndAuditsReuse()
    {
        var (user, rawToken) = SeedUserWithActiveRefreshToken();

        // Legitimate rotation first, exactly like a real client refreshing.
        var firstRefresh = await CreateHandler().Handle(new RefreshAccessTokenCommand(rawToken, "127.0.0.1"), CancellationToken.None);
        Assert.True(firstRefresh.IsSuccess);
        var newRawToken = firstRefresh.Value.RefreshToken;

        _fixture.DbContext.ChangeTracker.Clear();

        // An attacker (or a client with a stale cached token) replays the now-rotated-away original.
        var replayResult = await CreateHandler().Handle(new RefreshAccessTokenCommand(rawToken, "10.0.0.1"), CancellationToken.None);

        Assert.True(replayResult.IsFailure);
        Assert.Equal("Auth.InvalidRefreshToken", replayResult.FirstError.Code);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.RefreshTokenReuseDetected && e.ActorUserId == user.Id);

        // The critical behavior: the legitimately-rotated newer token must also die, not just the replayed one.
        var newTokenHash = _jwtTokenService.HashRefreshToken(newRawToken);
        var newToken = await _fixture.DbContext.RefreshTokens.SingleAsync(t => t.TokenHash == newTokenHash);
        Assert.False(newToken.IsActive);

        _fixture.DbContext.ChangeTracker.Clear();
        var secondRefreshAttempt = await CreateHandler().Handle(new RefreshAccessTokenCommand(newRawToken, "127.0.0.1"), CancellationToken.None);
        Assert.True(secondRefreshAttempt.IsFailure);
    }

    [Fact]
    public async Task Handle_WithUnknownToken_ReturnsInvalidTokenError()
    {
        var result = await CreateHandler().Handle(new RefreshAccessTokenCommand("not-a-real-token", "127.0.0.1"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidRefreshToken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithExpiredToken_ReturnsInvalidTokenErrorWithoutTriggeringReuseDetection()
    {
        var user = AppUser.Create("bob", "hash", PersonName.Create("Test", "User"), ContactInfo.Create("bob@test.local"));
        _fixture.DbContext.AppUsers.Add(user);

        var rawToken = _jwtTokenService.GenerateRefreshToken();
        var token = RefreshToken.Create(user.Id, _jwtTokenService.HashRefreshToken(rawToken), DateTimeOffset.UtcNow.AddDays(-1), "127.0.0.1");
        _fixture.DbContext.RefreshTokens.Add(token);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new RefreshAccessTokenCommand(rawToken, "127.0.0.1"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidRefreshToken", result.FirstError.Code);
        Assert.DoesNotContain(_audit.Events, e => e.EventType == AuditEventTypes.RefreshTokenReuseDetected);
    }

    public void Dispose() => _fixture.Dispose();
}
