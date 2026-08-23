using System.Security.Cryptography;
using System.Text;

namespace GreenLand.Application.Features.Shared.Auth;

/// <summary>Shared by EnableMfaCommandHandler (hashing new codes) and VerifyMfaCommandHandler (matching submitted ones).</summary>
public static class RecoveryCodeHasher
{
    public static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant())));
}
