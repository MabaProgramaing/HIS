using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.WorkCalendars;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveRequests;

/// <summary>Counts the working days a <see cref="Domain.Entities.Hr.LeaveRequest"/> actually spans -- excludes weekend days
/// (per the facility's real work calendar, spec §46.1 -- <see cref="WorkCalendarResolver"/>) and facility
/// public holidays.</summary>
public static class LeaveWorkingDaysCalculator
{
    public static async Task<decimal> CountWorkingDaysAsync(
        IApplicationDbContext dbContext,
        Guid? facilityId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        var (weekendDay1, weekendDay2) = await WorkCalendarResolver.ResolveAsync(dbContext, facilityId, startDate, cancellationToken);

        var holidays = await dbContext.PublicHolidays.AsNoTracking()
            .Where(h => h.IsActive && h.HolidayDate >= startDate && h.HolidayDate <= endDate && (h.FacilityId == null || h.FacilityId == facilityId))
            .Select(h => h.HolidayDate)
            .ToListAsync(cancellationToken);

        var holidaySet = holidays.ToHashSet();

        decimal count = 0;

        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            var isWeekend = date.DayOfWeek == weekendDay1 || date.DayOfWeek == weekendDay2;

            if (!isWeekend && !holidaySet.Contains(date))
                count++;
        }

        return count;
    }
}
