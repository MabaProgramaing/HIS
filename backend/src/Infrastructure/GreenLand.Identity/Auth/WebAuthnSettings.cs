namespace GreenLand.Identity.Auth;

public sealed class WebAuthnSettings
{
    public const string SectionName = "WebAuthn";

    public required string ServerDomain { get; init; }

    public required string ServerName { get; init; }

    public required IReadOnlyList<string> Origins { get; init; }
}
