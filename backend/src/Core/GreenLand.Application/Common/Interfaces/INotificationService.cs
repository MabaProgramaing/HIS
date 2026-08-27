using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// The Notification Engine's runtime (spec §102) -- a plain injected Application service, the same shape
/// as <see cref="GreenLand.Application.Features.Hr.Workflows.Runtime.IWorkflowRuntime"/>, that turns "tell
/// this employee about this event" into real <see cref="Notification"/> rows and (optionally) a real
/// email. Unlike <c>IWorkflowRuntime</c>, this service commits its own work (see the implementation's own
/// doc comment for why) -- a notification is a side effect of the caller's real action, never something
/// the caller's own transaction should be able to roll back by forgetting to save.
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// Always records one <see cref="NotificationChannel.InApp"/> row. When <paramref name="sendEmail"/> is
    /// true and the recipient has a work or personal email on file, also records and attempts to send one
    /// <see cref="NotificationChannel.Email"/> row. Never throws -- a delivery failure (bad address,
    /// unconfigured/unreachable SMTP, anything) is caught, logged, and reflected as that row's
    /// <see cref="NotificationDeliveryStatus.Failed"/> status, never propagated back into the caller's own
    /// business action.
    /// </summary>
    Task NotifyAsync(
        Guid recipientEmployeeId,
        NotificationType type,
        string subject,
        string body,
        bool sendEmail,
        string? referenceEntityType = null,
        Guid? referenceEntityId = null,
        CancellationToken cancellationToken = default);
}
