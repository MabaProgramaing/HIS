using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.Notifications.Jobs;

/// <summary>Daily Hangfire recurring job (registered in <c>Program.cs</c>) implementing spec §102's
/// "Probation ending" notification.</summary>
public sealed class ProbationEndingNotificationJob(
    IApplicationDbContext dbContext, INotificationService notificationService, IDateTimeProvider dateTimeProvider, ILogger<ProbationEndingNotificationJob> logger)
{
    private const int LookaheadDays = 14;
    private const int DedupWindowDays = 7;
    private const string ReferenceEntityTypeName = "ProbationRecord";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
            var horizon = today.AddDays(LookaheadDays);
            var dedupCutoff = dateTimeProvider.UtcNow.AddDays(-DedupWindowDays);

            // Still-open probation only (see ProbationRecord.IsOpen) -- a record that already reached a
            // final Confirmed/Terminated outcome has nothing left to remind anyone about.
            var ending = await dbContext.ProbationRecords.AsNoTracking()
                .Where(p => (p.Status == ProbationStatus.InProgress || p.Status == ProbationStatus.Extended || p.Status == ProbationStatus.ImprovementPlan)
                    && p.CurrentEndDate >= today && p.CurrentEndDate <= horizon)
                .Select(p => new { p.Id, p.EmployeeId, p.CurrentEndDate })
                .ToListAsync(cancellationToken);

            if (ending.Count == 0)
                return;

            var candidateIds = ending.Select(p => p.Id).ToList();

            var alreadyNotifiedIds = (await dbContext.Notifications.AsNoTracking()
                .Where(n => n.Type == NotificationType.ProbationEnding && n.ReferenceEntityType == ReferenceEntityTypeName
                    && n.ReferenceEntityId != null && candidateIds.Contains(n.ReferenceEntityId.Value) && n.CreatedAt >= dedupCutoff)
                .Select(n => n.ReferenceEntityId!.Value)
                .ToListAsync(cancellationToken))
                .ToHashSet();

            var notifiedCount = 0;

            foreach (var record in ending)
            {
                if (alreadyNotifiedIds.Contains(record.Id))
                    continue;

                var body = $"Your probation period ends on {record.CurrentEndDate:yyyy-MM-dd}.";

                await notificationService.NotifyAsync(
                    record.EmployeeId, NotificationType.ProbationEnding, "Probation period ending soon", body, sendEmail: true,
                    ReferenceEntityTypeName, record.Id, cancellationToken);

                notifiedCount++;
            }

            if (notifiedCount > 0)
                logger.LogInformation("ProbationEndingNotificationJob notified {Count} employee(s) of an ending probation period.", notifiedCount);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ProbationEndingNotificationJob failed.");
        }
    }
}
