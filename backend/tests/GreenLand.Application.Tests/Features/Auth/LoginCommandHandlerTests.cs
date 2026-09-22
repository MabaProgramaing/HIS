using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Shared.Auth.Commands.Login;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Auth;

public class LoginCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakePasswordHasher _passwordHasher = new();
    private readonly FakeAuthTokenIssuer _tokenIssuer = new();
    private readonly FakeCacheService _cache = new();
    private readonly FakeAuditService _audit = new();

    private LoginCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _passwordHasher, _tokenIssuer, _cache, _audit, NullLogger<LoginCommandHandler>.Instance);

    private AppUser SeedUser(string username, string password, bool isActive = true, Action<AppUser>? configure = null)
    {
        var user = AppUser.Create(
            username, _passwordHasher.Hash(password), PersonName.Create("Test", "User"), ContactInfo.Create($"{username}@test.local"));

        if (!isActive)
            user.Deactivate();

        // Anything the test needs on the user is set before the insert. Seeding first and attaching
        // a detached copy afterwards is the shape the child-insert guard exists to refuse (HIS-104),
        // and here it was never necessary.
        configure?.Invoke(user);

        _fixture.DbContext.AppUsers.Add(user);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return user;
    }

    [Fact]
    public async Task Handle_WithCorrectPassword_ReturnsTokensAndAuditsSuccess()
    {
        var user = SeedUser("alice", "Secret123!");

        var result = await CreateHandler().Handle(new LoginCommand("alice", "Secret123!", "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.RequiresMfa);
        Assert.NotNull(result.Value.Tokens);
        Assert.Contains(_tokenIssuer.IssuedForUserIds, id => id == user.Id);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.LoginSucceeded && e.ActorUserId == user.Id);
    }

    [Fact]
    public async Task Handle_WithWrongPassword_IncrementsFailedAttemptsAndAuditsFailure()
    {
        var user = SeedUser("bob", "Correct1!");

        var result = await CreateHandler().Handle(new LoginCommand("bob", "Wrong!", "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidCredentials", result.FirstError.Code);

        var reloaded = await _fixture.DbContext.AppUsers.FindAsync(user.Id);
        Assert.Equal(1, reloaded!.FailedLoginAttempts);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.LoginFailed && e.ActorUserId == user.Id);
    }

    [Fact]
    public async Task Handle_AfterFiveFailedAttempts_LocksAccountAndAudits()
    {
        SeedUser("carol", "Correct1!");

        for (var i = 0; i < 5; i++)
        {
            _fixture.DbContext.ChangeTracker.Clear();
            await CreateHandler().Handle(new LoginCommand("carol", "Wrong!", "127.0.0.1", "test-agent"), CancellationToken.None);
        }

        var reloaded = await _fixture.DbContext.AppUsers.SingleAsync(u => u.Username == "carol");
        Assert.True(reloaded.IsLockedOut);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.AccountLocked);
    }

    [Fact]
    public async Task Handle_WhileLocked_RejectsEvenTheCorrectPassword()
    {
        SeedUser("dave", "Correct1!");

        for (var i = 0; i < 5; i++)
        {
            _fixture.DbContext.ChangeTracker.Clear();
            await CreateHandler().Handle(new LoginCommand("dave", "Wrong!", "127.0.0.1", "test-agent"), CancellationToken.None);
        }

        _fixture.DbContext.ChangeTracker.Clear();
        var result = await CreateHandler().Handle(new LoginCommand("dave", "Correct1!", "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.AccountLocked", result.FirstError.Code);
        // The whole point of failing closed on lockout: no token issuance attempt at all.
        Assert.Empty(_tokenIssuer.IssuedForUserIds);
    }

    [Fact]
    public async Task Handle_WithMfaEnabled_ReturnsChallengeInsteadOfIssuingTokens()
    {
        SeedUser("erin", "Correct1!", configure: u =>
        {
            u.BeginMfaSetup("SECRET");
            u.EnableMfa();
        });

        var result = await CreateHandler().Handle(new LoginCommand("erin", "Correct1!", "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.RequiresMfa);
        Assert.NotNull(result.Value.MfaChallengeToken);
        Assert.Null(result.Value.Tokens);
        Assert.Empty(_tokenIssuer.IssuedForUserIds);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.MfaChallengeIssued);
    }

    [Fact]
    public async Task Handle_WithNonExistentUsername_ReturnsGenericInvalidCredentials()
    {
        var result = await CreateHandler().Handle(new LoginCommand("nobody", "whatever", "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidCredentials", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithDeactivatedAccount_ReturnsGenericInvalidCredentials()
    {
        SeedUser("frank", "Correct1!", isActive: false);

        var result = await CreateHandler().Handle(new LoginCommand("frank", "Correct1!", "127.0.0.1", "test-agent"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidCredentials", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
