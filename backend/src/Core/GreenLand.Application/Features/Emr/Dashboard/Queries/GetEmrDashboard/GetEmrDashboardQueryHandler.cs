using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Dashboard.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Dashboard.Queries.GetEmrDashboard;

/// <summary>
/// Cross-patient operational counts for the EMR landing dashboard: workload (open/today's
/// encounters), safety follow-ups (unacknowledged critical labs, active alerts), and pending
/// referrals. Counts only -- each card links to the screen that owns the underlying list.
/// </summary>
public sealed class GetEmrDashboardQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEmrDashboardQuery, Result<EmrDashboardDto>>
{
    public async Task<Result<EmrDashboardDto>> Handle(GetEmrDashboardQuery request, CancellationToken cancellationToken)
    {
        var totalActivePatients = await dbContext.Patients.AsNoTracking()
            .CountAsync(p => p.IsActive, cancellationToken);

        var encountersInProgress = await dbContext.Encounters.AsNoTracking()
            .CountAsync(e => e.Status == EncounterStatus.InProgress, cancellationToken);

        // DateTimeOffset range comparisons don't translate on the SQLite test provider (see
        // GetConsumptionTrendQueryHandler), so the today-count filters in memory over start times.
        var startedTimes = await dbContext.Encounters.AsNoTracking()
            .Select(e => e.StartedAt)
            .ToListAsync(cancellationToken);

        var todayUtc = DateTimeOffset.UtcNow.Date;
        var encountersStartedToday = startedTimes.Count(startedAt => startedAt.UtcDateTime >= todayUtc);

        var unacknowledgedCriticalLabs = await dbContext.LaboratoryResults.AsNoTracking()
            .CountAsync(r => r.CriticalFlag && r.CriticalAcknowledgedAt == null, cancellationToken);

        var activeClinicalAlerts = await dbContext.ClinicalAlerts.AsNoTracking()
            .CountAsync(a => a.Status == ClinicalAlertStatus.Active, cancellationToken);

        var pendingReferrals = await dbContext.Referrals.AsNoTracking()
            .CountAsync(r => r.Status == ReferralStatus.Pending, cancellationToken);

        return Result.Success(new EmrDashboardDto(
            totalActivePatients,
            encountersInProgress,
            encountersStartedToday,
            unacknowledgedCriticalLabs,
            activeClinicalAlerts,
            pendingReferrals));
    }
}
