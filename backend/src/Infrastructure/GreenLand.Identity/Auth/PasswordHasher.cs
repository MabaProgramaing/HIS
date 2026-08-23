using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Shared;
using Konscious.Security.Cryptography;
using Microsoft.AspNetCore.Identity;

namespace GreenLand.Identity.Auth;

/// <summary>
/// Argon2id for new/changed passwords, with transparent fallback verification against the legacy
/// ASP.NET Identity (PBKDF2) hashes seeded/created before this migration -- NeedsRehash lets callers
/// (LoginCommandHandler) upgrade a user's hash to Argon2id the next time they successfully log in,
/// so no bulk migration or forced password reset is needed.
/// </summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private const string Prefix = "$argon2id$v=19$";
    private const int MemoryKb = 65536;
    private const int Iterations = 3;
    private const int Parallelism = 2;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    private readonly PasswordHasher<AppUser> _legacyHasher = new();

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = ComputeHash(password, salt, MemoryKb, Iterations, Parallelism, HashSize);

        return string.Create(CultureInfo.InvariantCulture,
            $"{Prefix}m={MemoryKb},t={Iterations},p={Parallelism}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}");
    }

    public bool Verify(string password, string hash)
    {
        if (!hash.StartsWith(Prefix, StringComparison.Ordinal))
        {
            try
            {
                return _legacyHasher.VerifyHashedPassword(null!, hash, password) != PasswordVerificationResult.Failed;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        var segments = hash[Prefix.Length..].Split('$');
        if (segments.Length != 3)
        {
            return false;
        }

        var parameters = segments[0].Split(',');
        var memoryKb = int.Parse(parameters[0]["m=".Length..], CultureInfo.InvariantCulture);
        var iterations = int.Parse(parameters[1]["t=".Length..], CultureInfo.InvariantCulture);
        var parallelism = int.Parse(parameters[2]["p=".Length..], CultureInfo.InvariantCulture);
        var salt = Convert.FromBase64String(segments[1]);
        var expectedHash = Convert.FromBase64String(segments[2]);

        var actualHash = ComputeHash(password, salt, memoryKb, iterations, parallelism, expectedHash.Length);
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    public bool NeedsRehash(string hash) => !hash.StartsWith(Prefix, StringComparison.Ordinal);

    private static byte[] ComputeHash(string password, byte[] salt, int memoryKb, int iterations, int parallelism, int hashSize)
    {
        using var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            DegreeOfParallelism = parallelism,
            MemorySize = memoryKb,
            Iterations = iterations,
        };

        return argon2.GetBytes(hashSize);
    }
}
