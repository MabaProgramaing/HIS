using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.Notifications;

/// <summary>See <see cref="INotificationService"/> for the contract. This implementation calls
/// <see cref="IApplicationDbContext.SaveChangesAsync"/> itself -- unlike
/// <see cref="Workflows.Runtime.IWorkflowRuntime"/>, whose methods rely on the calling command handler's
/// own <c>IUnitOfWork.SaveChangesAsync</c>, most of THIS service's callers are recurring jobs
/// (<c>CredentialExpiryNotificationJob</c> and friends) with no surrounding command handler/unit of work
/// that would otherwise persist these rows. A command-handler caller (e.g.
/// <c>ApproveLeaveRequestCommandHandler</c>, which already saved its own changes beforehand) simply gets
/// one extra, harmless <c>SaveChangesAsync</c> flush on the same scoped DbContext. This asymmetry with
/// <c>IWorkflowRuntime</c> is intentional -- do not "fix" it into matching that service's contract.</summary>
public sealed class NotificationService(
    IApplicationDbContext dbContext, IEmailService emailService, IDateTimeProvider dateTimeProvider, ILogger<NotificationService> logger)
    : INotificationService
{
    public async Task NotifyAsync(
        Guid recipientEmployeeId,
        NotificationType type,
        string subject,
        string body,
        bool sendEmail,
        string? referenceEntityType = null,
        Guid? referenceEntityId = null,
        CancellationToken cancellationToken = default)
    {
        // Top-level safety net: a notification is a side effect of the caller's real business action (an
        // approval, a scan job, ...) and must NEVER throw back into it, no matter what goes wrong here --
        // including an unexpected failure before the email-specific try/catch below is even reached.
        try
        {
            var now = dateTimeProvider.UtcNow;

            var inAppNotification = Notification.Create(recipientEmployeeId, type, NotificationChannel.InApp, subject, body, referenceEntityType, referenceEntityId);
            inAppNotification.MarkSent(now);
            dbContext.Notifications.Add(inAppNotification);

            if (sendEmail)
                await TryQueueEmailAsync(recipientEmployeeId, type, subject, body, referenceEntityType, referenceEntityId, now, cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex, "NotifyAsync failed for recipient employee {RecipientEmployeeId}, type {NotificationType} -- " +
                "the triggering business action must not be affected by this.", recipientEmployeeId, type);
        }
    }

    private async Task TryQueueEmailAsync(
        Guid recipientEmployeeId, NotificationType type, string subject, string body,
        string? referenceEntityType, Guid? referenceEntityId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var recipient = await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id == recipientEmployeeId)
            .Select(e => new { e.WorkEmail, e.PersonalEmail })
            .FirstOrDefaultAsync(cancellationToken);

        var emailAddress = recipient?.WorkEmail ?? recipient?.PersonalEmail;

        if (string.IsNullOrWhiteSpace(emailAddress))
            return;

        var emailNotification = Notification.Create(recipientEmployeeId, type, NotificationChannel.Email, subject, body, referenceEntityType, referenceEntityId);
        dbContext.Notifications.Add(emailNotification);

        try
        {
            var htmlBody = System.Net.WebUtility.HtmlEncode(body).Replace("\n", "<br/>");
            await emailService.SendAsync(emailAddress, subject, htmlBody, cancellationToken);
            emailNotification.MarkSent(now);
        }
        catch (Exception ex)
        {
            // Expected/handled case -- a bad address or an unconfigured/unreachable SMTP server never
            // aborts the in-app notification that was already queued above; only this row is marked Failed.
            emailNotification.MarkFailed();
            logger.LogWarning(
                ex, "Failed to email-notify employee {RecipientEmployeeId} of {NotificationType}; the in-app notification was still recorded.",
                recipientEmployeeId, type);
        }
    }
}
