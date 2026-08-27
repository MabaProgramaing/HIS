using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.Notifications.Jobs;

/// <summary>Daily Hangfire recurring job (registered in <c>Program.cs</c>) implementing spec §102's
/// "Contract expiring" notification.</summary>
public sealed class ContractExpiryNotificationJob(
    IApplicationDbContext dbContext, INotificationService notificationService, IDateTimeProvider dateTimeProvider, ILogger<ContractExpiryNotificationJob> logger)
{
    private const int LookaheadDays = 30;
    private const int DedupWindowDays = 7;
    private const string ReferenceEntityTypeName = "EmploymentContract";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
            var horizon = today.AddDays(LookaheadDays);
            var dedupCutoff = dateTimeProvider.UtcNow.AddDays(-DedupWindowDays);

            var expiring = await dbContext.EmploymentContracts.AsNoTracking()
                .Where(c => c.Status == ContractStatus.Active && c.EndDate != null && c.EndDate >= today && c.EndDate <= horizon)
                .Select(c => new { c.Id, c.EmployeeId, c.ContractNumber, c.EndDate })
                .ToListAsync(cancellationToken);

            if (expiring.Count == 0)
                return;

            var candidateIds = expiring.Select(c => c.Id).ToList();

            var alreadyNotifiedIds = (await dbContext.Notifications.AsNoTracking()
                .Where(n => n.Type == NotificationType.ContractExpiring && n.ReferenceEntityType == ReferenceEntityTypeName
                    && n.ReferenceEntityId != null && candidateIds.Contains(n.ReferenceEntityId.Value) && n.CreatedAt >= dedupCutoff)
                .Select(n => n.ReferenceEntityId!.Value)
                .ToListAsync(cancellationToken))
                .ToHashSet();

            var notifiedCount = 0;

            foreach (var contract in expiring)
            {
                if (alreadyNotifiedIds.Contains(contract.Id))
                    continue;

                var body = $"Your employment contract {contract.ContractNumber} expires on {contract.EndDate:yyyy-MM-dd}.";

                await notificationService.NotifyAsync(
                    contract.EmployeeId, NotificationType.ContractExpiring, "Employment contract expiring soon", body, sendEmail: true,
                    ReferenceEntityTypeName, contract.Id, cancellationToken);

                notifiedCount++;
            }

            if (notifiedCount > 0)
                logger.LogInformation("ContractExpiryNotificationJob notified {Count} employee(s) of an expiring contract.", notifiedCount);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ContractExpiryNotificationJob failed.");
        }
    }
}
