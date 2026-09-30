using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Integrations.Webhooks;

public sealed class WebhookOptions
{
    public const string SectionName = "Webhooks";

    /// <summary>
    /// Server-side key every webhook signing secret is derived from. Not set means webhooks are off: nothing is
    /// signed with a guessable default, and creating a subscription says why it cannot be done.
    /// </summary>
    public string? SigningKey { get; set; }

    /// <summary>
    /// Development only: lets a subscription point at plain <c>http://</c> and at this machine or the private network,
    /// so a receiver can be run locally. Never enable in production: it removes the server-side request forgery guard.
    /// </summary>
    public bool AllowLocalTargets { get; set; }

    public int RequestTimeoutSeconds { get; set; } = 10;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(SigningKey) && SigningKey.Length >= 32;
}

/// <summary>
/// Derives and applies webhook signing secrets. A secret is <c>HMAC(serverKey, subscriptionId, version)</c>, so
/// nothing secret is stored: rotating is incrementing the version, and a database backup holds nothing a
/// receiver's secret could be rebuilt from without the server key.
///
/// Every delivery carries <c>X-Webhook-Signature: v1=HMAC-SHA256(secret, "{timestamp}.{body}")</c>. The
/// timestamp is inside the signed text so a receiver can refuse an old request that someone replays.
/// </summary>
public sealed class WebhookSigner(IOptions<WebhookOptions> options)
{
    public const string SecretPrefix = "whsec_";

    public bool IsConfigured => options.Value.IsConfigured;

    public string DeriveSecret(Guid subscriptionId, int secretVersion)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Webhook signing key is not configured.");

        var mac = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(options.Value.SigningKey!),
            Encoding.UTF8.GetBytes($"webhook-secret:{subscriptionId:N}:{secretVersion}"));

        return SecretPrefix + Convert.ToBase64String(mac).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static string Sign(string secret, long unixTimestamp, string body)
    {
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{unixTimestamp}.{body}"));

        return "v1=" + Convert.ToHexString(mac).ToLowerInvariant();
    }
}
