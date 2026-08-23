using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Shared.Auth;
using GreenLand.Application.Features.Shared.Auth.Commands.VerifyMfa;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Auth;

public class VerifyMfaCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCacheService _cache = new();
    private readonly FakeTotpService _totp = new();
    private readonly FakeAuthTokenIssuer _tokenIssuer = new();
    private readonly FakeAuditService _audit = new();

    private VerifyMfaCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _cache, _totp, _tokenIssuer, _audit);

    private async Task<(AppUser User, string ChallengeToken)> SeedUserWithPendingChallenge()
    {
        var user = AppUser.Create("erin", "hash", PersonName.Create("Test", "User"), ContactInfo.Create("erin@test.local"));
        user.BeginMfaSetup("SECRET");
        user.EnableMfa();

        _fixture.DbContext.AppUsers.Add(user);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var challengeToken = "challenge-token-1";
        await _cache.SetAsync(CacheKeys.MfaChallenge(challengeToken), user.Id, TimeSpan.FromMinutes(5));

        return (user, challengeToken);
    }

    [Fact]
    public async Task Handle_WithValidTotpCode_IssuesTokensAndConsumesTheChallenge()
    {
        var (user, challengeToken) = await SeedUserWithPendingChallenge();

        var result = await CreateHandler().Handle(
            new VerifyMfaCommand(challengeToken, FakeTotpService.ValidCode, "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(user.Id, result.Value.UserId);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.MfaVerificationSucceeded);

        // Challenge is single-use: presenting it again, even with a correct code, must fail.
        var replay = await CreateHandler().Handle(
            new VerifyMfaCommand(challengeToken, FakeTotpService.ValidCode, "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(replay.IsFailure);
        Assert.Equal("Auth.InvalidMfaChallenge", replay.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithWrongCode_FailsAndAuditsWithoutIssuingTokens()
    {
        var (_, challengeToken) = await SeedUserWithPendingChallenge();

        var result = await CreateHandler().Handle(new VerifyMfaCommand(challengeToken, "000000", "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidMfaCode", result.FirstError.Code);
        Assert.Empty(_tokenIssuer.IssuedForUserIds);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.MfaVerificationFailed);
    }

    [Fact]
    public async Task Handle_WithValidRecoveryCode_IssuesTokensAndMarksTheCodeUsed()
    {
        var (user, challengeToken) = await SeedUserWithPendingChallenge();

        var recoveryCode = MfaRecoveryCode.Create(user.Id, RecoveryCodeHasher.Hash("AAAA-BBBB"));
        _fixture.DbContext.MfaRecoveryCodes.Add(recoveryCode);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new VerifyMfaCommand(challengeToken, "AAAA-BBBB", "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.MfaRecoveryCodeUsed);

        var reloaded = await _fixture.DbContext.MfaRecoveryCodes.SingleAsync(c => c.Id == recoveryCode.Id);
        Assert.True(reloaded.IsUsed);
    }

    [Fact]
    public async Task Handle_ReusingAnAlreadyUsedRecoveryCode_Fails()
    {
        var user = AppUser.Create("frank", "hash", PersonName.Create("Test", "User"), ContactInfo.Create("frank@test.local"));
        user.BeginMfaSetup("SECRET");
        user.EnableMfa();
        _fixture.DbContext.AppUsers.Add(user);

        var recoveryCode = MfaRecoveryCode.Create(user.Id, RecoveryCodeHasher.Hash("CCCC-DDDD"));
        _fixture.DbContext.MfaRecoveryCodes.Add(recoveryCode);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var firstChallenge = "challenge-a";
        await _cache.SetAsync(CacheKeys.MfaChallenge(firstChallenge), user.Id, TimeSpan.FromMinutes(5));
        var firstAttempt = await CreateHandler().Handle(new VerifyMfaCommand(firstChallenge, "CCCC-DDDD", "127.0.0.1", "test-agent"), CancellationToken.None);
        Assert.True(firstAttempt.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();
        var secondChallenge = "challenge-b";
        await _cache.SetAsync(CacheKeys.MfaChallenge(secondChallenge), user.Id, TimeSpan.FromMinutes(5));
        var secondAttempt = await CreateHandler().Handle(new VerifyMfaCommand(secondChallenge, "CCCC-DDDD", "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(secondAttempt.IsFailure);
        Assert.Equal("Auth.InvalidMfaCode", secondAttempt.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownChallengeToken_ReturnsInvalidChallenge()
    {
        var result = await CreateHandler().Handle(
            new VerifyMfaCommand("never-issued-token", FakeTotpService.ValidCode, "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidMfaChallenge", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
