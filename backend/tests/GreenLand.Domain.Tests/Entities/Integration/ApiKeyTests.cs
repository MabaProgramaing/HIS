using GreenLand.Domain.Entities.Integration;

namespace GreenLand.Domain.Tests.Entities.Integration;

public class ApiKeyTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);

    private static ApiKey NewKey(DateTimeOffset? expiresAt = null) =>
        ApiKey.Issue(Guid.NewGuid(), "abc123def456", new string('a', 64), "store-1", Now, expiresAt);

    [Fact]
    public void AFreshKey_IsUsable()
    {
        var key = NewKey();

        Assert.True(key.IsUsable(Now));
        Assert.False(key.IsRevoked);
    }

    [Fact]
    public void AKey_StopsBeingUsable_AtItsExpiry()
    {
        var key = NewKey(expiresAt: Now.AddDays(30));

        Assert.True(key.IsUsable(Now.AddDays(29)));
        Assert.False(key.IsUsable(Now.AddDays(30)));
        Assert.False(key.IsUsable(Now.AddDays(31)));
    }

    [Fact]
    public void AKey_CannotExpireBeforeItIsIssued()
    {
        Assert.Throws<ArgumentException>(() => NewKey(expiresAt: Now));
        Assert.Throws<ArgumentException>(() => NewKey(expiresAt: Now.AddMinutes(-1)));
    }

    [Fact]
    public void Revoke_RecordsWhyWhoAndWhen_AndEndsUsability()
    {
        var key = NewKey();

        key.Revoke("  laptop stolen ", "admin", Now.AddHours(1));

        Assert.True(key.IsRevoked);
        Assert.Equal("laptop stolen", key.RevokedReason);
        Assert.Equal("admin", key.RevokedBy);
        Assert.Equal(Now.AddHours(1), key.RevokedAt);
        Assert.False(key.IsUsable(Now.AddHours(2)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Revoke_NeedsAReason(string reason)
    {
        Assert.Throws<ArgumentException>(() => NewKey().Revoke(reason, "admin", Now));
    }

    [Fact]
    public void Revoke_TwiceThrows()
    {
        var key = NewKey();
        key.Revoke("first", "admin", Now);

        Assert.Throws<InvalidOperationException>(() => key.Revoke("second", "admin", Now));
    }

    /// <summary>The grace window during rotation may shorten a key's life, never lengthen it.</summary>
    [Fact]
    public void ExpireNoLaterThan_ShortensAKeyWithNoExpiry()
    {
        var key = NewKey();

        key.ExpireNoLaterThan(Now.AddHours(24));

        Assert.Equal(Now.AddHours(24), key.ExpiresAt);
    }

    [Fact]
    public void ExpireNoLaterThan_NeverExtendsAKeyThatExpiresSooner()
    {
        var key = NewKey(expiresAt: Now.AddHours(2));

        key.ExpireNoLaterThan(Now.AddHours(24));

        Assert.Equal(Now.AddHours(2), key.ExpiresAt);
    }

    [Fact]
    public void ExpireNoLaterThan_BringsALaterExpiryForward()
    {
        var key = NewKey(expiresAt: Now.AddDays(90));

        key.ExpireNoLaterThan(Now.AddHours(24));

        Assert.Equal(Now.AddHours(24), key.ExpiresAt);
    }

    [Fact]
    public void Issue_RequiresAPrefixAHashAndAnApplication()
    {
        Assert.Throws<ArgumentException>(() => ApiKey.Issue(Guid.Empty, "p", "h", null, Now, null));
        Assert.Throws<ArgumentException>(() => ApiKey.Issue(Guid.NewGuid(), " ", "h", null, Now, null));
        Assert.Throws<ArgumentException>(() => ApiKey.Issue(Guid.NewGuid(), "p", " ", null, Now, null));
    }

    [Fact]
    public void RecordUse_StampsLastUsedAt()
    {
        var key = NewKey();

        key.RecordUse(Now.AddMinutes(5));

        Assert.Equal(Now.AddMinutes(5), key.LastUsedAt);
    }
}
