using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Shared.Auth.Commands.MarkSessionCompromised;
using GreenLand.Application.Features.Shared.Auth.Commands.RevokeAllSessions;
using GreenLand.Application.Features.Shared.Auth.Commands.RevokeOtherSessions;
using GreenLand.Application.Features.Shared.Auth.Commands.RevokeSession;
using GreenLand.Application.Features.Shared.Auth.Queries.GetMySessions;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Auth;

/// <summary>Covers GetMySessions, RevokeSession, RevokeOtherSessions, RevokeAllSessions, and MarkSessionCompromised together -- they share the same seeding shape and IDOR-protection concern.</summary>
public class SessionManagementCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeAuditService _audit = new();

    private Session SeedSession(Guid userId, SessionStatus status = SessionStatus.Active)
    {
        var session = Session.Create(
            userId, "127.0.0.1", "test-agent", "Chrome", "120", "Windows", "11",
            SessionDeviceType.Desktop, TimeSpan.FromDays(7), "password", mfaCompleted: false);

        if (status == SessionStatus.Revoked)
            session.Revoke(SessionRevokedBy.User, "pre-revoked for test setup");

        _fixture.DbContext.Sessions.Add(session);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return session;
    }

    // --- GetMySessionsQuery ---

    [Fact]
    public async Task GetMySessions_MarksTheCallersOwnSessionAsCurrent_AndOthersAsNotCurrent()
    {
        var userId = Guid.NewGuid();
        var current = SeedSession(userId);
        var other = SeedSession(userId);
        _currentUser.UserId = userId;
        _currentUser.SessionId = current.Id;

        var result = await new GetMySessionsQueryHandler(_fixture.DbContext, _currentUser).Handle(new GetMySessionsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.True(result.Value.Single(s => s.Id == current.Id).IsCurrent);
        Assert.False(result.Value.Single(s => s.Id == other.Id).IsCurrent);
    }

    [Fact]
    public async Task GetMySessions_DoesNotReturnAnotherUsersSessions()
    {
        var userId = Guid.NewGuid();
        SeedSession(userId);
        SeedSession(Guid.NewGuid()); // another user entirely
        _currentUser.UserId = userId;

        var result = await new GetMySessionsQueryHandler(_fixture.DbContext, _currentUser).Handle(new GetMySessionsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
    }

    [Fact]
    public async Task GetMySessions_ExcludesRevokedSessions()
    {
        var userId = Guid.NewGuid();
        SeedSession(userId, SessionStatus.Revoked);
        _currentUser.UserId = userId;

        var result = await new GetMySessionsQueryHandler(_fixture.DbContext, _currentUser).Handle(new GetMySessionsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    // --- RevokeSessionCommand ---

    [Fact]
    public async Task RevokeSession_OwnedByCaller_RevokesAndAudits()
    {
        var userId = Guid.NewGuid();
        var session = SeedSession(userId);
        _currentUser.UserId = userId;

        var handler = new RevokeSessionCommandHandler(_fixture.UnitOfWork, _currentUser, _audit);
        var result = await handler.Handle(new RevokeSessionCommand(session.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reloaded = await _fixture.DbContext.Sessions.SingleAsync(s => s.Id == session.Id);
        Assert.Equal(SessionStatus.Revoked, reloaded.Status);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.SessionRevoked && e.ActorUserId == userId);
    }

    [Fact]
    public async Task RevokeSession_OwnedByAnotherUser_ReturnsNotFoundAndDoesNotRevoke()
    {
        var owner = Guid.NewGuid();
        var attacker = Guid.NewGuid();
        var victimSession = SeedSession(owner);
        _currentUser.UserId = attacker;

        var handler = new RevokeSessionCommandHandler(_fixture.UnitOfWork, _currentUser, _audit);
        var result = await handler.Handle(new RevokeSessionCommand(victimSession.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Session.NotFound", result.FirstError.Code);
        var reloaded = await _fixture.DbContext.Sessions.SingleAsync(s => s.Id == victimSession.Id);
        Assert.Equal(SessionStatus.Active, reloaded.Status);
    }

    [Fact]
    public async Task RevokeSession_CalledTwice_IsIdempotent()
    {
        var userId = Guid.NewGuid();
        var session = SeedSession(userId);
        _currentUser.UserId = userId;

        var handler = new RevokeSessionCommandHandler(_fixture.UnitOfWork, _currentUser, _audit);
        var first = await handler.Handle(new RevokeSessionCommand(session.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var second = await handler.Handle(new RevokeSessionCommand(session.Id), CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
    }

    // --- RevokeOtherSessionsCommand ---

    [Fact]
    public async Task RevokeOtherSessions_PreservesCurrentSession_RevokesOnlyTheRest()
    {
        var userId = Guid.NewGuid();
        var current = SeedSession(userId);
        var other1 = SeedSession(userId);
        var other2 = SeedSession(userId);
        _currentUser.UserId = userId;
        _currentUser.SessionId = current.Id;

        var handler = new RevokeOtherSessionsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _audit);
        var result = await handler.Handle(new RevokeOtherSessionsCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(SessionStatus.Active, (await _fixture.DbContext.Sessions.SingleAsync(s => s.Id == current.Id)).Status);
        Assert.Equal(SessionStatus.Revoked, (await _fixture.DbContext.Sessions.SingleAsync(s => s.Id == other1.Id)).Status);
        Assert.Equal(SessionStatus.Revoked, (await _fixture.DbContext.Sessions.SingleAsync(s => s.Id == other2.Id)).Status);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.SessionRevokedOthers);
    }

    [Fact]
    public async Task RevokeOtherSessions_OnlyEverTouchesTheCallersOwnSessions()
    {
        var userId = Guid.NewGuid();
        var current = SeedSession(userId);
        var someoneElsesSession = SeedSession(Guid.NewGuid());
        _currentUser.UserId = userId;
        _currentUser.SessionId = current.Id;

        var handler = new RevokeOtherSessionsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _audit);
        await handler.Handle(new RevokeOtherSessionsCommand(), CancellationToken.None);

        Assert.Equal(SessionStatus.Active, (await _fixture.DbContext.Sessions.SingleAsync(s => s.Id == someoneElsesSession.Id)).Status);
    }

    // --- RevokeAllSessionsCommand ---

    [Fact]
    public async Task RevokeAllSessions_RevokesEveryActiveSessionIncludingCurrent()
    {
        var userId = Guid.NewGuid();
        var current = SeedSession(userId);
        var other = SeedSession(userId);
        _currentUser.UserId = userId;
        _currentUser.SessionId = current.Id;

        var handler = new RevokeAllSessionsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _audit);
        var result = await handler.Handle(new RevokeAllSessionsCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(SessionStatus.Revoked, (await _fixture.DbContext.Sessions.SingleAsync(s => s.Id == current.Id)).Status);
        Assert.Equal(SessionStatus.Revoked, (await _fixture.DbContext.Sessions.SingleAsync(s => s.Id == other.Id)).Status);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.SessionRevokedAll);
    }

    // --- MarkSessionCompromisedCommand ---

    [Fact]
    public async Task MarkSessionCompromised_OwnedByCaller_MarksCompromisedAndAudits()
    {
        var userId = Guid.NewGuid();
        var session = SeedSession(userId);
        _currentUser.UserId = userId;

        var handler = new MarkSessionCompromisedCommandHandler(_fixture.UnitOfWork, _currentUser, _audit);
        var result = await handler.Handle(new MarkSessionCompromisedCommand(session.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reloaded = await _fixture.DbContext.Sessions.SingleAsync(s => s.Id == session.Id);
        Assert.Equal(SessionStatus.Compromised, reloaded.Status);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.SessionMarkedCompromised);
    }

    [Fact]
    public async Task MarkSessionCompromised_OwnedByAnotherUser_ReturnsNotFound()
    {
        var owner = Guid.NewGuid();
        var attacker = Guid.NewGuid();
        var victimSession = SeedSession(owner);
        _currentUser.UserId = attacker;

        var handler = new MarkSessionCompromisedCommandHandler(_fixture.UnitOfWork, _currentUser, _audit);
        var result = await handler.Handle(new MarkSessionCompromisedCommand(victimSession.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Session.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
