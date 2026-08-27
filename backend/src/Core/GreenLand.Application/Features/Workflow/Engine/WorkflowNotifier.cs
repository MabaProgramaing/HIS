using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Engine;

/// <summary>
/// The single place notification intents are created (spec §32): always persists the in-app
/// notification, and queues an email delivery when the recipient has an address and their
/// per-category preference allows it. Escalations override preferences by policy (spec §35) —
/// critical operational notices cannot be muted. Instantiated over the ambient DbContext so it
/// participates in the caller's transaction.
/// </summary>
public sealed class WorkflowNotifier(IApplicationDbContext dbContext)
{
    private static readonly HashSet<string> PreferenceExemptCategories = ["escalation"];

    public async Task NotifyAsync(
        Guid recipientId,
        string title,
        string body,
        string category,
        Guid? workflowInstanceId = null,
        Guid? taskId = null,
        string? deepLink = null,
        CancellationToken cancellationToken = default)
    {
        var notification = WorkflowNotification.Create(
            recipientId, title, body, category, workflowInstanceId, taskId, deepLink);
        dbContext.WorkflowNotifications.Add(notification);

        var email = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == recipientId && u.IsActive)
            .Select(u => u.ContactInfo.Email)
            .FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(email))
            return;

        if (!PreferenceExemptCategories.Contains(notification.Category))
        {
            var emailEnabled = await dbContext.WorkflowNotificationPreferences.AsNoTracking()
                .Where(p => p.UserId == recipientId && p.Category == notification.Category)
                .Select(p => (bool?)p.EmailEnabled)
                .FirstOrDefaultAsync(cancellationToken) ?? true;
            if (!emailEnabled)
                return;
        }

        dbContext.WorkflowNotificationDeliveries.Add(WorkflowNotificationDelivery.Create(
            notification.Id, WorkflowNotificationChannel.Email, email));
    }
}
