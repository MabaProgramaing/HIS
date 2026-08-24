using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Specifications;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveRequests;

/// <summary>Counts the working days a <see cref="LeaveRequest"/> actually spans -- excludes weekend days
/// (per the employee's shift assignment covering <paramref name="startDate"/>, the same "what shift was
/// this employee on" lookup the Attendance Engine uses) and facility public holidays. Documented v1
/// simplification: an employee with no shift assignment at all has no weekend definition to exclude by, so
/// every calendar day in the range counts -- the same "no shift context" fallback already used elsewhere in
/// this build rather than guessing a default weekend.</summary>
public static class LeaveWorkingDaysCalculator
{
    public static async Task<decimal> CountWorkingDaysAsync(
        IUnitOfWork unitOfWork,
        IApplicationDbContext dbContext,
        Guid employeeId,
        Guid? facilityId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        var shiftAssignment = await unitOfWork.Repository<EmployeeShiftAssignment>()
            .FirstOrDefaultAsync(new EmployeeShiftAssignmentAsOfDateSpec(employeeId, startDate), cancellationToken);

        var shift = shiftAssignment is null ? null : await unitOfWork.Repository<Shift>().GetByIdAsync(shiftAssignment.ShiftId, cancellationToken);

        var holidays = await dbContext.PublicHolidays.AsNoTracking()
            .Where(h => h.IsActive && h.HolidayDate >= startDate && h.HolidayDate <= endDate && (h.FacilityId == null || h.FacilityId == facilityId))
            .Select(h => h.HolidayDate)
            .ToListAsync(cancellationToken);

        var holidaySet = holidays.ToHashSet();

        decimal count = 0;

        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            var isWeekend = shift is not null && (date.DayOfWeek == shift.WeekendDay1 || date.DayOfWeek == shift.WeekendDay2);

            if (!isWeekend && !holidaySet.Contains(date))
                count++;
        }

        return count;
    }
}
