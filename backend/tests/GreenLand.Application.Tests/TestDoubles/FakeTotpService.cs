using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>The real RFC 6238 algorithm (TotpService in GreenLand.Identity) was verified separately against an independent generator; these tests only need deterministic accept/reject behavior.</summary>
public sealed class FakeTotpService : ITotpService
{
    public const string ValidCode = "111111";

    public string GenerateSecret() => "FAKESECRETFAKESECRET";

    public string GenerateProvisioningUri(string secret, string accountName) => $"otpauth://totp/fake?secret={secret}&account={accountName}";

    public bool ValidateCode(string secret, string code) => code == ValidCode;
}
