using GreenLand.Domain.Entities.Integration;

namespace GreenLand.Domain.Tests.Entities.Integration;

public class IpAllowListTests
{
    [Theory]
    [InlineData("203.0.113.5", "203.0.113.5/32")]
    [InlineData(" 203.0.113.5 ", "203.0.113.5/32")]
    [InlineData("203.0.113.0/24", "203.0.113.0/24")]
    [InlineData("203.0.113.77/24", "203.0.113.0/24")]
    [InlineData("10.0.0.0/8", "10.0.0.0/8")]
    [InlineData("0.0.0.0/0", "0.0.0.0/0")]
    [InlineData("2001:db8::1", "2001:db8::1/128")]
    [InlineData("2001:db8:abcd::/48", "2001:db8:abcd::/48")]
    [InlineData("2001:db8:abcd:1234::9/48", "2001:db8:abcd::/48")]
    [InlineData("::ffff:203.0.113.5", "203.0.113.5/32")]
    public void ARange_IsStoredInOneCanonicalForm_WithHostBitsMaskedOff(string typed, string expected)
    {
        Assert.Equal(expected, IpAllowList.Normalize(typed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-ip")]
    [InlineData("256.1.1.1")]
    [InlineData("10.0.0.0/33")]
    [InlineData("10.0.0.0/-1")]
    [InlineData("10.0.0.0/abc")]
    [InlineData("2001:db8::/129")]
    [InlineData("10.0.0.0/8/8")]
    [InlineData("example.com")]
    public void AnythingElse_IsNotARange(string? typed)
    {
        Assert.Null(IpAllowList.Normalize(typed));
    }

    [Theory]
    [InlineData("203.0.113.5", "203.0.113.5", true)]
    [InlineData("203.0.113.6", "203.0.113.5", false)]
    [InlineData("203.0.113.0", "203.0.113.0/24", true)]
    [InlineData("203.0.113.255", "203.0.113.0/24", true)]
    [InlineData("203.0.114.0", "203.0.113.0/24", false)]
    [InlineData("203.0.112.255", "203.0.113.0/24", false)]
    [InlineData("10.255.255.255", "10.0.0.0/8", true)]
    [InlineData("11.0.0.0", "10.0.0.0/8", false)]
    [InlineData("203.0.113.130", "203.0.113.128/25", true)]
    [InlineData("203.0.113.127", "203.0.113.128/25", false)]
    [InlineData("8.8.8.8", "0.0.0.0/0", true)]
    [InlineData("2001:db8:abcd:1::5", "2001:db8:abcd::/48", true)]
    [InlineData("2001:db8:abce::5", "2001:db8:abcd::/48", false)]
    [InlineData("2001:db8::1", "2001:db8::1", true)]
    [InlineData("::ffff:203.0.113.9", "203.0.113.0/24", true)]
    public void Contains_MatchesExactlyTheRange(string address, string typedRange, bool expected)
    {
        var range = IpAllowList.Normalize(typedRange)!;

        Assert.Equal(expected, IpAllowList.Contains([range], address));
    }

    [Fact]
    public void AnAddressOfAnotherFamily_OrNoAddressAtAll_NeverMatches()
    {
        Assert.False(IpAllowList.Contains(["10.0.0.0/8"], "2001:db8::1"));
        Assert.False(IpAllowList.Contains(["2001:db8::/32"], "10.0.0.1"));
        Assert.False(IpAllowList.Contains(["0.0.0.0/0"], null));
        Assert.False(IpAllowList.Contains(["0.0.0.0/0"], "garbage"));
    }

    [Fact]
    public void AnyRangeInTheList_IsEnough()
    {
        Assert.True(IpAllowList.Contains(["10.0.0.0/8", "203.0.113.0/24"], "203.0.113.9"));
        Assert.False(IpAllowList.Contains(["10.0.0.0/8", "203.0.113.0/24"], "198.51.100.1"));
        Assert.False(IpAllowList.Contains([], "203.0.113.9"));
    }
}

public class ClientApplicationAccessLimitsTests
{
    private static ClientApplication New() => ClientApplication.Create("POS", null, ["billing:sales-invoices:read"]);

    [Fact]
    public void ANewApplication_HasNoLimits_SoAnyAddressIsAllowed()
    {
        var app = New();

        Assert.Empty(app.AllowedIpRanges);
        Assert.Null(app.RateLimitPerMinute);
        Assert.True(app.AllowsAddress("203.0.113.5"));
        Assert.True(app.AllowsAddress(null));
    }

    [Fact]
    public void WithAnAllowList_OnlyThoseAddressesAreAllowed_AndAnUnknownAddressIsNot()
    {
        var app = New();

        app.SetAccessLimits(["203.0.113.0/24", "198.51.100.7"], 120);

        Assert.True(app.AllowsAddress("203.0.113.44"));
        Assert.True(app.AllowsAddress("198.51.100.7"));
        Assert.False(app.AllowsAddress("198.51.100.8"));
        Assert.False(app.AllowsAddress("10.0.0.1"));
        Assert.False(app.AllowsAddress(null));
        Assert.False(app.AllowsAddress("not-an-ip"));
        Assert.Equal(120, app.RateLimitPerMinute);
    }

    [Fact]
    public void TheList_IsNormalised_DeduplicatedAndSorted()
    {
        var app = New();

        app.SetAccessLimits(["203.0.113.5", "203.0.113.5/32", " 10.0.0.9/8 ", ""], null);

        Assert.Equal(["10.0.0.0/8", "203.0.113.5/32"], app.AllowedIpRanges.ToArray());
    }

    [Fact]
    public void AnEmptyList_LiftsTheRestriction()
    {
        var app = New();
        app.SetAccessLimits(["203.0.113.0/24"], 50);

        app.SetAccessLimits([], null);

        Assert.Empty(app.AllowedIpRanges);
        Assert.Null(app.RateLimitPerMinute);
        Assert.True(app.AllowsAddress("10.0.0.1"));
    }

    [Fact]
    public void AnInvalidEntry_IsRefused_AndChangesNothing()
    {
        var app = New();
        app.SetAccessLimits(["203.0.113.0/24"], 50);

        Assert.Throws<ArgumentException>(() => app.SetAccessLimits(["203.0.113.0/24", "nonsense"], 60));

        Assert.Equal(["203.0.113.0/24"], app.AllowedIpRanges.ToArray());
        Assert.Equal(50, app.RateLimitPerMinute);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(ClientApplication.MaxRateLimitPerMinute + 1)]
    public void ARateLimitOutsideTheBounds_IsRefused(int limit)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => New().SetAccessLimits([], limit));
    }

    [Fact]
    public void TooManyRanges_AreRefused()
    {
        var many = Enumerable.Range(1, 51).Select(i => $"10.0.{i}.0/24");

        Assert.Throws<ArgumentException>(() => New().SetAccessLimits(many, null));
    }
}
