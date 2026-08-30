using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Attendance;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GreenLand.Application.Common.HealthChecks;

/// <summary>
/// Spec §54 Operational Administration gap-analysis finding: raw attendance punches skipped because their
/// period was closed (see <see cref="AttendanceRecalculationBacklogCalculator"/>) previously left no trace
/// anywhere to build a real backlog check against -- this is that check, now that
/// <c>SkippedAttendanceRecalculation</c> gives it something real to count. Reported as
/// <see cref="HealthStatus.Degraded"/>, not <see cref="HealthStatus.Unhealthy"/> -- a real backlog needs an
/// HR admin to reopen the period or otherwise act, but it is not an outage and the API keeps serving traffic.
/// </summary>
public sealed class AttendanceRecalculationBacklogHealthCheck(IApplicationDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var backlog = await AttendanceRecalculationBacklogCalculator.GetCurrentBacklogAsync(dbContext, cancellationToken);

        var data = new Dictionary<string, object> { ["backlogCount"] = backlog.Count };

        return backlog.Count > 0
            ? HealthCheckResult.Degraded($"{backlog.Count} attendance recalculation(s) are still pending because their period was closed at ingest time.", data: data)
            : HealthCheckResult.Healthy("No pending attendance recalculation backlog.", data);
    }
}
