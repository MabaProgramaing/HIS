using System.Security.Cryptography;
using System.Text;

namespace GreenLand.Application.Features.Integrations;

/// <summary>
/// Issues and checks API keys. A key looks like <c>glk_&lt;prefix&gt;_&lt;secret&gt;</c>: the prefix is a short
/// public identifier used to find the record, the secret is 256 bits from the operating system's CSPRNG. Only
/// a SHA-256 hash of the whole key is ever stored.
/// </summary>
public static class ApiKeyGenerator
{
    public const string Scheme = "glk";

    private const int PrefixBytes = 6;
    private const int SecretBytes = 32;

    public sealed record IssuedKey(string FullKey, string Prefix, string Hash);

    public static IssuedKey Generate()
    {
        var prefix = Convert.ToHexString(RandomNumberGenerator.GetBytes(PrefixBytes)).ToLowerInvariant();
        var secret = Base64Url(RandomNumberGenerator.GetBytes(SecretBytes));
        var fullKey = $"{Scheme}_{prefix}_{secret}";

        return new IssuedKey(fullKey, prefix, Hash(fullKey));
    }

    public static string Hash(string fullKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fullKey))).ToLowerInvariant();

    /// <summary>Splits a presented key into its prefix; false when it is not shaped like one of ours.</summary>
    public static bool TryReadPrefix(string? presented, out string prefix)
    {
        prefix = string.Empty;

        if (string.IsNullOrWhiteSpace(presented))
            return false;

        // The secret is base64url, which can itself contain '_', so split off only the first two parts.
        var parts = presented.Split('_', 3);

        if (parts.Length != 3 || parts[0] != Scheme || parts[1].Length != PrefixBytes * 2 || parts[2].Length == 0)
            return false;

        prefix = parts[1];
        return true;
    }

    /// <summary>Constant-time comparison, so response time does not reveal how much of a guess was right.</summary>
    public static bool Matches(string presentedKey, string storedHash)
    {
        var presented = Encoding.ASCII.GetBytes(Hash(presentedKey));
        var stored = Encoding.ASCII.GetBytes(storedHash);

        return CryptographicOperations.FixedTimeEquals(presented, stored);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
