using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Rostering;

/// <summary>Spec §41: "Track all changes after publishing." Every roster-entry command calls this after
/// making its actual change -- it's a no-op while the period is still Draft/Review/Approval (normal
/// planning edits aren't "changes after publishing"), and once the period is Published it both logs the
/// before/after and drops the period into <see cref="RosterPeriodStatus.Modified"/> in the same call.</summary>
public static class RosterEntryChangeTracker
{
    public static async Task TrackIfNeededAsync(
        IUnitOfWork unitOfWork,
        RosterPeriod period,
        Guid rosterEntryId,
        Guid? previousEmployeeId,
        Guid? newEmployeeId,
        string? reason,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (period.Status is not (RosterPeriodStatus.Published or RosterPeriodStatus.Modified))
            return;

        if (period.Status == RosterPeriodStatus.Published)
        {
            period.MarkModified();
            unitOfWork.Repository<RosterPeriod>().Update(period);
        }

        var log = RosterEntryChangeLog.Create(rosterEntryId, previousEmployeeId, newEmployeeId, reason, now);
        await unitOfWork.Repository<RosterEntryChangeLog>().AddAsync(log, cancellationToken);
    }
}
