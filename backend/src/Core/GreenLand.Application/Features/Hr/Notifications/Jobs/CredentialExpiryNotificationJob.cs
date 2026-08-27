using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.Notifications.Jobs;

/// <summary>Daily Hangfire recurring job (registered in <c>Program.cs</c>) implementing spec §102's
/// "Credential expiring" notification. A plain class, not a MediatR request -- nothing calls this
/// synchronously expecting a typed <see cref="GreenLand.Application.Common.Models.Result"/>.</summary>
public sealed class CredentialExpiryNotificationJob(
    IApplicationDbContext dbContext, INotificationService notificationService, IDateTimeProvider dateTimeProvider, ILogger<CredentialExpiryNotificationJob> logger)
{
    private const int LookaheadDays = 30;
    private const int DedupWindowDays = 7;
    private const string ReferenceEntityTypeName = "Credential";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
            var horizon = today.AddDays(LookaheadDays);
            var dedupCutoff = dateTimeProvider.UtcNow.AddDays(-DedupWindowDays);

            var expiring = await dbContext.Credentials.AsNoTracking()
                .Where(c => c.IsCurrentVersion
                    && (c.Status == CredentialVerificationStatus.Verified || c.Status == CredentialVerificationStatus.Expiring)
                    && c.ExpiryDate != null && c.ExpiryDate >= today && c.ExpiryDate <= horizon)
                .Select(c => new { c.Id, c.EmployeeId, c.CredentialNumber, c.Category, c.ExpiryDate })
                .ToListAsync(cancellationToken);

            if (expiring.Count == 0)
                return;

            var candidateIds = expiring.Select(c => c.Id).ToList();

            var alreadyNotifiedIds = (await dbContext.Notifications.AsNoTracking()
                .Where(n => n.Type == NotificationType.CredentialExpiring && n.ReferenceEntityType == ReferenceEntityTypeName
                    && n.ReferenceEntityId != null && candidateIds.Contains(n.ReferenceEntityId.Value) && n.CreatedAt >= dedupCutoff)
                .Select(n => n.ReferenceEntityId!.Value)
                .ToListAsync(cancellationToken))
                .ToHashSet();

            var notifiedCount = 0;

            foreach (var credential in expiring)
            {
                if (alreadyNotifiedIds.Contains(credential.Id))
                    continue;

                var body = $"Your {credential.Category} credential ({credential.CredentialNumber}) expires on {credential.ExpiryDate:yyyy-MM-dd}.";

                await notificationService.NotifyAsync(
                    credential.EmployeeId, NotificationType.CredentialExpiring, "Credential expiring soon", body, sendEmail: true,
                    ReferenceEntityTypeName, credential.Id, cancellationToken);

                notifiedCount++;
            }

            if (notifiedCount > 0)
                logger.LogInformation("CredentialExpiryNotificationJob notified {Count} employee(s) of an expiring credential.", notifiedCount);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "CredentialExpiryNotificationJob failed.");
        }
    }
}
