using GreenLand.Application.Features.Integrations;

namespace GreenLand.Application.Tests.Features.Integrations;

public class ApiKeyGeneratorTests
{
    [Fact]
    public void AGeneratedKey_HasTheExpectedShape()
    {
        var issued = ApiKeyGenerator.Generate();

        Assert.StartsWith("glk_", issued.FullKey);
        Assert.Equal(12, issued.Prefix.Length);
        Assert.Matches("^[0-9a-f]{12}$", issued.Prefix);
        Assert.StartsWith($"glk_{issued.Prefix}_", issued.FullKey);

        // 32 random bytes as unpadded base64url is 43 characters.
        var secret = issued.FullKey[$"glk_{issued.Prefix}_".Length..];
        Assert.Equal(43, secret.Length);
        Assert.Matches("^[A-Za-z0-9_-]+$", secret);
    }

    [Fact]
    public void GeneratedKeys_AreUnique()
    {
        var keys = Enumerable.Range(0, 500).Select(_ => ApiKeyGenerator.Generate()).ToList();

        Assert.Equal(500, keys.Select(k => k.FullKey).Distinct().Count());
        Assert.Equal(500, keys.Select(k => k.Prefix).Distinct().Count());
    }

    [Fact]
    public void TheHash_IsSha256Hex_AndDoesNotContainTheSecret()
    {
        var issued = ApiKeyGenerator.Generate();

        Assert.Equal(64, issued.Hash.Length);
        Assert.Matches("^[0-9a-f]{64}$", issued.Hash);
        Assert.Equal(issued.Hash, ApiKeyGenerator.Hash(issued.FullKey));
        Assert.DoesNotContain(issued.FullKey[^10..], issued.Hash);
    }

    [Fact]
    public void Matches_AcceptsTheRightKey_AndRejectsAnyOther()
    {
        var issued = ApiKeyGenerator.Generate();

        Assert.True(ApiKeyGenerator.Matches(issued.FullKey, issued.Hash));
        Assert.False(ApiKeyGenerator.Matches(issued.FullKey + "x", issued.Hash));
        Assert.False(ApiKeyGenerator.Matches(ApiKeyGenerator.Generate().FullKey, issued.Hash));
        Assert.False(ApiKeyGenerator.Matches(issued.FullKey[..^1] + (issued.FullKey[^1] == 'A' ? "B" : "A"), issued.Hash));
    }

    [Fact]
    public void TryReadPrefix_ReadsAGeneratedKey()
    {
        var issued = ApiKeyGenerator.Generate();

        Assert.True(ApiKeyGenerator.TryReadPrefix(issued.FullKey, out var prefix));
        Assert.Equal(issued.Prefix, prefix);
    }

    /// <summary>The secret is base64url, so it can itself contain underscores; a strict three-way split would reject real keys.</summary>
    [Fact]
    public void TryReadPrefix_AcceptsASecretContainingUnderscores()
    {
        Assert.True(ApiKeyGenerator.TryReadPrefix("glk_0123456789ab_a_b_c-d", out var prefix));
        Assert.Equal("0123456789ab", prefix);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-key")]
    [InlineData("xyz_0123456789ab_secret")]
    [InlineData("glk_short_secret")]
    [InlineData("glk_0123456789ab_")]
    [InlineData("glk_0123456789ab")]
    public void TryReadPrefix_RejectsAnythingNotShapedLikeOurs(string? presented)
    {
        Assert.False(ApiKeyGenerator.TryReadPrefix(presented, out _));
    }

    /// <summary>Over many keys, every generated one must survive the round trip through its own parser.</summary>
    [Fact]
    public void EveryGeneratedKey_ParsesBackToItsPrefix()
    {
        for (var i = 0; i < 2000; i++)
        {
            var issued = ApiKeyGenerator.Generate();

            Assert.True(ApiKeyGenerator.TryReadPrefix(issued.FullKey, out var prefix), issued.FullKey);
            Assert.Equal(issued.Prefix, prefix);
        }
    }
}
