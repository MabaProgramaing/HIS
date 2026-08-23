namespace GreenLand.Infrastructure.Services;

/// <summary>
/// Left blank in every environment until real SMTP credentials are provided -- SmtpEmailService
/// logs a warning and no-ops rather than crashing startup, so the app stays deployable while this
/// is empty.
/// </summary>
public sealed class EmailSettings
{
    public const string SectionName = "Email";

    public string Host { get; init; } = string.Empty;

    public int Port { get; init; } = 587;

    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public string FromAddress { get; init; } = string.Empty;

    public string FromName { get; init; } = "GreenLand HIS";

    public bool UseStartTls { get; init; } = true;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}
