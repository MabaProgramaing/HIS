namespace GreenLand.Infrastructure.Services;

/// <summary>
/// Left blank in every environment until a real OpenAI API key is provided -- via `dotnet user-secrets` in
/// Development (never appsettings.json, since this is a real billable credential, unlike e.g. the dev-only
/// JWT signing key), or a real secret store in production. OpenAiHrInsightsService returns a clear
/// not-configured failure rather than crashing startup, so the app stays deployable while this is empty.
/// </summary>
public sealed class OpenAiSettings
{
    public const string SectionName = "OpenAi";

    public string ApiKey { get; init; } = string.Empty;

    public string Model { get; init; } = "gpt-4o-mini";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
