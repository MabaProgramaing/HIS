namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Whether outgoing mail is configured on this server. <see cref="IEmailService"/> skips quietly when it is
/// not, which suits a password-reset link but not a patient reminder: a reminder must be recorded as
/// not sent, never as sent.
/// </summary>
public interface IEmailDeliveryStatus
{
    bool IsConfigured { get; }
}
