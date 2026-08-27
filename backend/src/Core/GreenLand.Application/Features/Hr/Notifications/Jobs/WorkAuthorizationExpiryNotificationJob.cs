using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.Notifications.Jobs;

/// <summary>Daily Hangfire recurring job (registered in <c>Program.cs</c>) implementing spec §190's
/// "Notifications" requirement for expiring work authorizations (visa/work permit/residency permit).
/// Mirrors CredentialExpiryNotificationJob's shape exactly.</summary>
public sealed class WorkAuthorizationExpiryNotificationJob(
    IApplicationDbContext dbContext, INotificationService notificationService, IDateTimeProvider dateTimeProvider, ILogger<WorkAuthorizationExpiryNotificationJob> logger)
{
    private const int LookaheadDays = 30;
    private const int DedupWindowDays = 7;
    private const string ReferenceEntityTypeName = "WorkAuthorization";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
            var horizon = today.AddDays(LookaheadDays);
            var dedupCutoff = dateTimeProvider.UtcNow.AddDays(-DedupWindowDays);

            var expiring = await dbContext.WorkAuthorizations.AsNoTracking()
                .Where(w => w.IsCurrentVersion && w.Status == WorkAuthorizationStatus.Active
                    && w.ExpirationDate != null && w.ExpirationDate >= today && w.ExpirationDate <= horizon)
                .Select(w => new { w.Id, w.EmployeeId, w.AuthorizationType, w.DocumentNumber, w.ExpirationDate })
                .ToListAsync(cancellationToken);

            if (expiring.Count == 0)
                return;

            var candidateIds = expiring.Select(w => w.Id).ToList();

            var alreadyNotifiedIds = (await dbContext.Notifications.AsNoTracking()
                .Where(n => n.Type == NotificationType.WorkAuthorizationExpiring && n.ReferenceEntityType == ReferenceEntityTypeName
                    && n.ReferenceEntityId != null && candidateIds.Contains(n.ReferenceEntityId.Value) && n.CreatedAt >= dedupCutoff)
                .Select(n => n.ReferenceEntityId!.Value)
                .ToListAsync(cancellationToken))
                .ToHashSet();

            var notifiedCount = 0;

            foreach (var workAuthorization in expiring)
            {
                if (alreadyNotifiedIds.Contains(workAuthorization.Id))
                    continue;

                var body = $"Your {workAuthorization.AuthorizationType} ({workAuthorization.DocumentNumber}) expires on {workAuthorization.ExpirationDate:yyyy-MM-dd}.";

                await notificationService.NotifyAsync(
                    workAuthorization.EmployeeId, NotificationType.WorkAuthorizationExpiring, "Work authorization expiring soon", body, sendEmail: true,
                    ReferenceEntityTypeName, workAuthorization.Id, cancellationToken);

                notifiedCount++;
            }

            if (notifiedCount > 0)
                logger.LogInformation("WorkAuthorizationExpiryNotificationJob notified {Count} employee(s) of an expiring work authorization.", notifiedCount);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "WorkAuthorizationExpiryNotificationJob failed.");
        }
    }
}
