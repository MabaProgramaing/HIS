using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Attendance;

/// <summary>
/// Spec §54 Operational Administration gap-analysis finding: computes today's real backlog of raw
/// attendance punches whose recalculation was skipped because their period was closed at the time (see
/// <see cref="SkippedAttendanceRecalculation"/>'s own doc comment for why this is derived at read time
/// rather than a mutable "resolved" flag). A (employee, date) pair drops out of the backlog once its
/// <see cref="AttendanceRecord.LastCalculatedAt"/> catches up past the skip -- i.e. the period reopened and
/// something (a fresh punch, a manual recalculation) actually recalculated it since.
/// </summary>
public static class AttendanceRecalculationBacklogCalculator
{
    public sealed record BacklogItem(Guid EmployeeId, DateOnly AttendanceDate, DateTimeOffset DetectedAt);

    public static async Task<List<BacklogItem>> GetCurrentBacklogAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        // Grouped/aggregated client-side, not via EF's GroupBy().Max() -- the SQLite provider used by this
        // build's test fixture cannot translate a Max() over a DateTimeOffset column (the same class of
        // DateTimeOffset-translation gap documented and worked around repeatedly elsewhere in this codebase).
        // This table is expected to stay small (one row per skipped punch, a genuinely exceptional event),
        // so fetching it whole is not a real cost.
        var allSkips = await dbContext.SkippedAttendanceRecalculations.AsNoTracking()
            .Select(s => new { s.EmployeeId, s.AttendanceDate, s.DetectedAt })
            .ToListAsync(cancellationToken);

        var skipGroups = allSkips
            .GroupBy(s => new { s.EmployeeId, s.AttendanceDate })
            .Select(g => new { g.Key.EmployeeId, g.Key.AttendanceDate, LastDetectedAt = g.Max(s => s.DetectedAt) })
            .ToList();

        if (skipGroups.Count == 0)
            return [];

        var employeeIds = skipGroups.Select(s => s.EmployeeId).Distinct().ToList();
        var minDate = skipGroups.Min(s => s.AttendanceDate);
        var maxDate = skipGroups.Max(s => s.AttendanceDate);

        // Narrowed server-side by employee/date (translatable), then matched precisely client-side --
        // DateTimeOffset comparisons and a set of (employee, date) pairs are not reliably translatable
        // across every provider this build targets (the same "narrow server-side, finish client-side"
        // precedent PayrollCalculationRunner already applies to its own DateTimeOffset-bounded reads).
        var candidateRecords = await dbContext.AttendanceRecords.AsNoTracking()
            .Where(r => employeeIds.Contains(r.EmployeeId) && r.AttendanceDate >= minDate && r.AttendanceDate <= maxDate)
            .Select(r => new { r.EmployeeId, r.AttendanceDate, r.LastCalculatedAt })
            .ToListAsync(cancellationToken);

        var lastCalculatedByPair = candidateRecords.ToDictionary(r => (r.EmployeeId, r.AttendanceDate), r => r.LastCalculatedAt);

        return skipGroups
            .Where(s => !lastCalculatedByPair.TryGetValue((s.EmployeeId, s.AttendanceDate), out var lastCalculatedAt) || lastCalculatedAt < s.LastDetectedAt)
            .Select(s => new BacklogItem(s.EmployeeId, s.AttendanceDate, s.LastDetectedAt))
            .ToList();
    }
}
