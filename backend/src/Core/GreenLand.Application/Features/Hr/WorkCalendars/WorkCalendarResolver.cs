using GreenLand.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkCalendars;

/// <summary>Resolves the weekend definition that actually applies for a given facility and date -- a
/// facility-specific active calendar wins, then an active company-wide one, then this build's original
/// hardcoded default (Friday/Saturday), preserving today's behavior for any environment with no calendar
/// configured at all. Mirrors <c>SchedulingPolicyResolver</c>'s own facility-then-company-wide-then-default
/// fallback shape exactly. <c>Shift</c> used to carry its own <c>WeekendDay1</c>/<c>WeekendDay2</c> fields
/// that <c>AttendanceCalculator</c> read straight off it -- this resolver replaces that so every shift at a
/// facility is judged against the identical weekend definition, never a per-shift one that could silently
/// disagree with a sibling shift (spec §46.1).</summary>
public static class WorkCalendarResolver
{
    public const DayOfWeek DefaultWeekendDay1 = DayOfWeek.Friday;

    public const DayOfWeek DefaultWeekendDay2 = DayOfWeek.Saturday;

    public static async Task<(DayOfWeek WeekendDay1, DayOfWeek? WeekendDay2)> ResolveAsync(
        IApplicationDbContext dbContext, Guid? facilityId, DateOnly asOfDate, CancellationToken cancellationToken)
    {
        var facilityCalendar = facilityId is not null
            ? await dbContext.WorkCalendars.AsNoTracking()
                .Where(c => c.FacilityId == facilityId && c.IsActive && c.EffectiveFrom <= asOfDate)
                .OrderByDescending(c => c.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var companyWideCalendar = facilityCalendar is null
            ? await dbContext.WorkCalendars.AsNoTracking()
                .Where(c => c.FacilityId == null && c.IsActive && c.EffectiveFrom <= asOfDate)
                .OrderByDescending(c => c.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var resolved = facilityCalendar ?? companyWideCalendar;

        return resolved is null
            ? (DefaultWeekendDay1, DefaultWeekendDay2)
            : (resolved.WeekendDay1, resolved.WeekendDay2);
    }
}
