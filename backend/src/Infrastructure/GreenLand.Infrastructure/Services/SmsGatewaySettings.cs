namespace GreenLand.Infrastructure.Services;

/// <summary>
/// A generic HTTP SMS gateway (section <c>Sms</c>). Palestinian bulk-SMS providers each have their own
/// HTTP API, but they all take a URL with credentials, a recipient and a text; templating the request
/// covers them without a class per provider. Placeholders: <c>{to}</c> (international digits, e.g.
/// 970591234567), <c>{message}</c>, <c>{sender}</c>. In <see cref="Url"/> they are URL-encoded; in
/// <see cref="Body"/> they are JSON-escaped when <see cref="ContentType"/> is JSON, form-encoded otherwise.
/// Secrets (API keys) go in the URL or <see cref="AuthorizationHeader"/> through environment variables,
/// never in appsettings.json.
/// </summary>
public sealed class SmsGatewaySettings
{
    public const string SectionName = "Sms";

    /// <summary>e.g. <c>https://sms.example.ps/api/send?user=...&amp;pass=...&amp;to={to}&amp;msg={message}&amp;sender={sender}</c>.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary><c>GET</c> or <c>POST</c>.</summary>
    public string Method { get; init; } = "GET";

    /// <summary>The POST body template; empty for a GET gateway.</summary>
    public string Body { get; init; } = string.Empty;

    public string ContentType { get; init; } = "application/json";

    /// <summary>The whole Authorization header value, e.g. <c>Bearer abc...</c>; empty when the URL carries credentials.</summary>
    public string AuthorizationHeader { get; init; } = string.Empty;

    /// <summary>The registered sender name shown on the patient's phone.</summary>
    public string SenderId { get; init; } = string.Empty;

    /// <summary>
    /// Text a successful response contains. Many gateways answer 200 with an error code in the body;
    /// when set, a response without it counts as a failure.
    /// </summary>
    public string SuccessMarker { get; init; } = string.Empty;

    public bool IsConfigured => Uri.TryCreate(Url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
