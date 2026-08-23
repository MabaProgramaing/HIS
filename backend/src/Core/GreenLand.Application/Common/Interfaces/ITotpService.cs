namespace GreenLand.Application.Common.Interfaces;

/// <summary>RFC 6238 TOTP: 6-digit codes, 30-second step, HMAC-SHA1 — the de facto standard every authenticator app expects.</summary>
public interface ITotpService
{
    string GenerateSecret();

    string GenerateProvisioningUri(string secret, string accountName);

    bool ValidateCode(string secret, string code);
}
