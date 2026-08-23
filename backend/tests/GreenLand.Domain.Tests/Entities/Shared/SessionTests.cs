using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Domain.Tests.Entities.Shared;

public class SessionTests
{
    private static Session CreateActive(TimeSpan? absoluteTimeout = null) => Session.Create(
        Guid.NewGuid(), "127.0.0.1", "Mozilla/5.0", "Chrome", "120", "Windows", "11",
        SessionDeviceType.Desktop, absoluteTimeout ?? TimeSpan.FromDays(7), "password", mfaCompleted: false);

    [Fact]
    public void Create_StartsActiveWithMatchingInitialAndLastNetworkInfo()
    {
        var session = CreateActive();

        Assert.Equal(SessionStatus.Active, session.Status);
        Assert.True(session.IsActive);
        Assert.Equal(session.InitialClientIp, session.LastClientIp);
        Assert.Null(session.RevokedAtUtc);
    }

    [Fact]
    public void IsActive_PastAbsoluteExpiry_IsFalseEvenThoughStatusIsStillActive()
    {
        var session = CreateActive(TimeSpan.FromMinutes(-1));

        Assert.Equal(SessionStatus.Active, session.Status);
        Assert.False(session.IsActive);
    }

    [Fact]
    public void RecordActivity_UpdatesLastSeenAndLastClientIp_ButNotInitialClientIp()
    {
        var session = CreateActive();
        var initialIp = session.InitialClientIp;

        session.RecordActivity("203.0.113.7");

        Assert.Equal(initialIp, session.InitialClientIp);
        Assert.Equal("203.0.113.7", session.LastClientIp);
    }

    [Fact]
    public void Revoke_SetsRevokedFieldsAndClearsIsActive()
    {
        var session = CreateActive();

        session.Revoke(SessionRevokedBy.User, "test reason");

        Assert.Equal(SessionStatus.Revoked, session.Status);
        Assert.Equal(SessionRevokedBy.User, session.RevokedBy);
        Assert.Equal("test reason", session.RevocationReason);
        Assert.NotNull(session.RevokedAtUtc);
        Assert.False(session.IsActive);
    }

    [Fact]
    public void Revoke_CalledTwice_IsIdempotentAndKeepsTheFirstRevocationReason()
    {
        var session = CreateActive();

        session.Revoke(SessionRevokedBy.User, "first reason");
        var firstRevokedAt = session.RevokedAtUtc;
        session.Revoke(SessionRevokedBy.Admin, "second reason");

        Assert.Equal(SessionRevokedBy.User, session.RevokedBy);
        Assert.Equal("first reason", session.RevocationReason);
        Assert.Equal(firstRevokedAt, session.RevokedAtUtc);
    }

    [Fact]
    public void MarkCompromised_SetsCompromisedStatusAndTimestamp()
    {
        var session = CreateActive();

        session.MarkCompromised("reported by user");

        Assert.Equal(SessionStatus.Compromised, session.Status);
        Assert.NotNull(session.CompromisedAtUtc);
        Assert.NotNull(session.RevokedAtUtc);
        Assert.False(session.IsActive);
    }
}
