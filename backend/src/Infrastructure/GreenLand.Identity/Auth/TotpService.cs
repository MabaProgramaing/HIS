using System.Security.Cryptography;
using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Identity.Auth;

/// <summary>
/// RFC 6238 TOTP over HMAC-SHA1 with a 30-second step and 6 digits — the parameters every
/// authenticator app (Google Authenticator, Authy, 1Password, ...) assumes by default, so no
/// per-account algorithm negotiation is needed.
/// </summary>
public sealed class TotpService : ITotpService
{
    private const int SecretBytesLength = 20;
    private const int Step = 30;
    private const int Digits = 6;
    private const string Issuer = "GreenLandHIS";
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public string GenerateSecret() => Base32Encode(RandomNumberGenerator.GetBytes(SecretBytesLength));

    public string GenerateProvisioningUri(string secret, string accountName) =>
        $"otpauth://totp/{Uri.EscapeDataString(Issuer)}:{Uri.EscapeDataString(accountName)}" +
        $"?secret={secret}&issuer={Uri.EscapeDataString(Issuer)}&digits={Digits}&period={Step}&algorithm=SHA1";

    public bool ValidateCode(string secret, string code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length != Digits || !code.All(char.IsAsciiDigit))
            return false;

        byte[] keyBytes;

        try
        {
            keyBytes = Base32Decode(secret);
        }
        catch (FormatException)
        {
            return false;
        }

        var counter = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / Step;

        // +-1 step tolerates minor clock drift between server and the user's device.
        for (var drift = -1; drift <= 1; drift++)
        {
            if (ComputeCode(keyBytes, counter + drift) == code)
                return true;
        }

        return false;
    }

    private static string ComputeCode(byte[] key, long counter)
    {
        var counterBytes = BitConverter.GetBytes(counter);

        if (BitConverter.IsLittleEndian)
            Array.Reverse(counterBytes);

        var hash = HMACSHA1.HashData(key, counterBytes);

        var offset = hash[^1] & 0x0F;

        var binaryCode = ((hash[offset] & 0x7F) << 24)
            | ((hash[offset + 1] & 0xFF) << 16)
            | ((hash[offset + 2] & 0xFF) << 8)
            | (hash[offset + 3] & 0xFF);

        var code = binaryCode % (int)Math.Pow(10, Digits);
        return code.ToString(new string('0', Digits));
    }

    private static string Base32Encode(byte[] data)
    {
        var result = new System.Text.StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0, bitsLeft = 0;

        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;

            while (bitsLeft >= 5)
            {
                bitsLeft -= 5;
                result.Append(Base32Alphabet[(buffer >> bitsLeft) & 0x1F]);
            }
        }

        if (bitsLeft > 0)
            result.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);

        return result.ToString();
    }

    private static byte[] Base32Decode(string base32)
    {
        base32 = base32.Trim().TrimEnd('=').ToUpperInvariant();

        var bytes = new List<byte>(base32.Length * 5 / 8);
        int buffer = 0, bitsLeft = 0;

        foreach (var c in base32)
        {
            var index = Base32Alphabet.IndexOf(c);

            if (index < 0)
                throw new FormatException($"'{c}' is not a valid Base32 character.");

            buffer = (buffer << 5) | index;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                bytes.Add((byte)((buffer >> bitsLeft) & 0xFF));
            }
        }

        return bytes.ToArray();
    }
}
