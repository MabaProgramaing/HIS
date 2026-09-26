using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Attendance.Specifications;
using GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Specifications;
using GreenLand.Application.Features.Hr.WorkCalendars;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Attendance;

/// <summary>
/// The Application-layer half of the Attendance Engine (spec §34) -- fetches whatever the pure
/// <see cref="AttendanceCalculator"/> needs (the employee's shift assignment for that day, the raw punches
/// in a window around it, and whether the day is a holiday) and upserts the resulting
/// <see cref="AttendanceRecord"/>. A plain static helper rather than a registered DI service, matching
/// this codebase's preference for direct repository use in handlers over an extra service layer --
/// every caller already has <see cref="IUnitOfWork"/>/<see cref="IApplicationDbContext"/> injected and
/// passes them straight through. Does not call SaveChangesAsync -- the calling handler owns that so this
/// composes into whatever else it's already persisting in the same transaction.
/// </summary>
public static class AttendanceRecalculationRunner
{
    /// <param name="adjustedCheckInAt">
    /// An approved <see cref="AttendanceAdjustmentRequest"/>'s corrected check-in, if this call is applying
    /// one. Pass null to leave whatever adjustment (if any) is already stored on the record untouched --
    /// only a non-null value here ever changes it.
    /// </param>
    /// <param name="adjustedCheckOutAt">Same as <paramref name="adjustedCheckInAt"/>, for check-out.</param>
    public static async Task<Result> RecalculateAsync(
        IUnitOfWork unitOfWork,
        IApplicationDbContext dbContext,
        Guid employeeId,
        DateOnly date,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        DateTimeOffset? adjustedCheckInAt = null,
        DateTimeOffset? adjustedCheckOutAt = null)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(employeeId, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{employeeId}' was not found."));

        var position = await unitOfWork.Repository<Position>().GetByIdAsync(employee.CurrentPositionId, cancellationToken);
        var facility = position is null ? null : await unitOfWork.Repository<Facility>().GetByIdAsync(position.FacilityId, cancellationToken);
        var timeZone = ResolveTimeZone(facility?.TimeZone);

        var shiftAssignment = await unitOfWork.Repository<EmployeeShiftAssignment>()
            .FirstOrDefaultAsync(new EmployeeShiftAssignmentAsOfDateSpec(employeeId, date), cancellationToken);

        var shift = shiftAssignment is null ? null : await unitOfWork.Repository<Shift>().GetByIdAsync(shiftAssignment.ShiftId, cancellationToken);

        var (windowStartUtc, windowEndUtc) = ComputeWindow(date, shift, timeZone);

        // The window-bounds half of this filter runs client-side, over just this one employee's raw
        // punches -- SQLite (used by this codebase's in-memory integration tests) cannot translate a
        // DateTimeOffset </> comparison server-side (its TEXT-based storage doesn't order correctly across
        // differing offsets) and refuses to run one rather than risk a silently wrong answer.
        var employeePunches = await dbContext.RawAttendanceTransactions.AsNoTracking()
            .Where(p => p.EmployeeId == employeeId)
            .ToListAsync(cancellationToken);

        var punches = employeePunches.Where(p => p.PunchTimestamp >= windowStartUtc && p.PunchTimestamp < windowEndUtc).ToList();

        var isHoliday = await dbContext.PublicHolidays.AsNoTracking()
            .AnyAsync(h => h.IsActive && h.HolidayDate == date && (h.FacilityId == null || h.FacilityId == facility!.Id), cancellationToken);

        var isOnApprovedLeave = await dbContext.LeaveRequests.AsNoTracking()
            .AnyAsync(l => l.EmployeeId == employeeId && l.Status == LeaveRequestStatus.Approved && l.StartDate <= date && l.EndDate >= date, cancellationToken);

        var (weekendDay1, weekendDay2) = await WorkCalendarResolver.ResolveAsync(dbContext, facility?.Id, date, cancellationToken);

        var recordRepository = unitOfWork.Repository<AttendanceRecord>();
        var existingRecord = await recordRepository.FirstOrDefaultAsync(new AttendanceRecordByEmployeeAndDateSpec(employeeId, date), cancellationToken);

        var effectiveAdjustedCheckInAt = adjustedCheckInAt ?? existingRecord?.AdjustedCheckInAt;
        var effectiveAdjustedCheckOutAt = adjustedCheckOutAt ?? existingRecord?.AdjustedCheckOutAt;

        var result = AttendanceCalculator.Calculate(
            date, shift, punches, isHoliday, timeZone, effectiveAdjustedCheckInAt, effectiveAdjustedCheckOutAt, isOnApprovedLeave,
            weekendDay1, weekendDay2);

        if (existingRecord is null)
        {
            if (shift is null && punches.Count == 0 && effectiveAdjustedCheckInAt is null && effectiveAdjustedCheckOutAt is null)
                return Result.Success();

            var newRecord = AttendanceRecord.Create(employeeId, date, result, now);
            newRecord.SetAdjustedTimes(effectiveAdjustedCheckInAt, effectiveAdjustedCheckOutAt);
            await recordRepository.AddAsync(newRecord, cancellationToken);
        }
        else
        {
            existingRecord.SetAdjustedTimes(effectiveAdjustedCheckInAt, effectiveAdjustedCheckOutAt);
            existingRecord.ApplyCalculation(result, now);
            recordRepository.Update(existingRecord);
        }

        return Result.Success();
    }

    /// <summary>
    /// Resolves which <see cref="AttendanceRecord.AttendanceDate"/> a single raw punch actually belongs to,
    /// so ingestion only ever recalculates the one real day instead of guessing at a range of candidates.
    /// Ordinarily that's just the punch's own local calendar date -- except for a punch landing in the
    /// early-morning tail of a shift that <see cref="Shift.CrossesMidnight"/>, which belongs to the
    /// previous day (the shift's start date), not the day the wall clock shows.
    /// </summary>
    public static async Task<DateOnly> ResolveAttendanceDateAsync(
        IUnitOfWork unitOfWork, Guid employeeId, DateTimeOffset punchTimestamp, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(employeeId, cancellationToken);
        var position = employee is null ? null : await unitOfWork.Repository<Position>().GetByIdAsync(employee.CurrentPositionId, cancellationToken);
        var facility = position is null ? null : await unitOfWork.Repository<Facility>().GetByIdAsync(position.FacilityId, cancellationToken);
        var timeZone = ResolveTimeZone(facility?.TimeZone);

        var local = TimeZoneInfo.ConvertTime(punchTimestamp, timeZone);
        var localDate = DateOnly.FromDateTime(local.DateTime);

        var shiftAssignment = await unitOfWork.Repository<EmployeeShiftAssignment>()
            .FirstOrDefaultAsync(new EmployeeShiftAssignmentAsOfDateSpec(employeeId, localDate), cancellationToken);

        if (shiftAssignment is null)
            return localDate;

        var shift = await unitOfWork.Repository<Shift>().GetByIdAsync(shiftAssignment.ShiftId, cancellationToken);

        if (shift is not { CrossesMidnight: true })
            return localDate;

        // A late checkout can land well past the shift's nominal end time (overtime), so comparing the
        // punch against the *previous* day's anchored shift window -- generously extended -- distinguishes
        // "the tail of yesterday's night shift" from "an early arrival for today's" more reliably than
        // comparing bare times-of-day would.
        var shiftSpan = shift.EndTime.ToTimeSpan() + TimeSpan.FromDays(1) - shift.StartTime.ToTimeSpan();
        var previousDate = localDate.AddDays(-1);
        var previousExpectedStart = previousDate.ToDateTime(shift.StartTime);
        var previousExpectedEndWithOvertimeBuffer = previousExpectedStart + shiftSpan + TimeSpan.FromHours(4);

        return local.DateTime >= previousExpectedStart && local.DateTime <= previousExpectedEndWithOvertimeBuffer
            ? previousDate
            : localDate;
    }

    private static (DateTimeOffset Start, DateTimeOffset End) ComputeWindow(DateOnly date, Shift? shift, TimeZoneInfo timeZone)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue);
        var buffer = TimeSpan.FromHours(4);
        var spanDays = shift?.CrossesMidnight == true ? 2 : 1;

        var localStart = DateTime.SpecifyKind(localMidnight - buffer, DateTimeKind.Unspecified);
        var localEnd = DateTime.SpecifyKind(localMidnight + TimeSpan.FromDays(spanDays) + buffer, DateTimeKind.Unspecified);

        var utcStart = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localStart, timeZone), TimeSpan.Zero);
        var utcEnd = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localEnd, timeZone), TimeSpan.Zero);

        return (utcStart, utcEnd);
    }

    /// <summary>
    /// Falls back to UTC for an id this host cannot resolve, which keeps a recalculation from throwing --
    /// but UTC is a different clock, so the facility's shift boundaries, lateness and overtime all move.
    /// The facility validators refuse an unresolvable id at the point it is set so this fallback is only
    /// ever reached by a blank one (genuinely "not configured") or by a row written before that check
    /// existed.
    /// </summary>
    private static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return TimeZoneInfo.Utc;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
