using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>The calculated, one-row-per-employee-per-day result of the Attendance Engine (spec §34) --
/// deliberately a separate table from <see cref="RawAttendanceTransaction"/> so recalculation never
/// touches the original punches. <see cref="AdjustedCheckInAt"/>/<see cref="AdjustedCheckOutAt"/> are the
/// only fields a human ever sets directly (via an approved <see cref="AttendanceAdjustmentRequest"/>);
/// every other field is always engine-derived and safe to recompute from scratch.</summary>
public sealed class AttendanceRecord : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public DateOnly AttendanceDate { get; private set; }

    public Guid? ShiftId { get; private set; }

    public DateTimeOffset? CheckInAt { get; private set; }

    public DateTimeOffset? CheckOutAt { get; private set; }

    public DateTimeOffset? AdjustedCheckInAt { get; private set; }

    public DateTimeOffset? AdjustedCheckOutAt { get; private set; }

    public int WorkingMinutes { get; private set; }

    public int RequiredMinutes { get; private set; }

    public int LateMinutes { get; private set; }

    public int EarlyLeaveMinutes { get; private set; }

    public int OvertimeMinutes { get; private set; }

    public int NightMinutes { get; private set; }

    public int WeekendMinutes { get; private set; }

    public int HolidayMinutes { get; private set; }

    public int BreakMinutes { get; private set; }

    public bool HasMissingPunch { get; private set; }

    public bool IsAbsent { get; private set; }

    public bool IsHoliday { get; private set; }

    public bool IsWeekend { get; private set; }

    /// <summary>True when an approved <see cref="LeaveRequest"/> covers this date -- the Attendance Engine
    /// suppresses <see cref="IsAbsent"/>/<see cref="HasMissingPunch"/> on a day like this, since the
    /// employee is legitimately not expected to punch in (spec §49's "Approved Leave" absence category).</summary>
    public bool IsOnApprovedLeave { get; private set; }

    public DateTimeOffset LastCalculatedAt { get; private set; }

    private AttendanceRecord()
    {
    }

    public static AttendanceRecord Create(Guid employeeId, DateOnly attendanceDate, AttendanceCalculationResult result, DateTimeOffset calculatedAt)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        var record = new AttendanceRecord
        {
            EmployeeId = employeeId,
            AttendanceDate = attendanceDate
        };

        record.ApplyCalculation(result, calculatedAt);

        return record;
    }

    public void ApplyCalculation(AttendanceCalculationResult result, DateTimeOffset calculatedAt)
    {
        ShiftId = result.ShiftId;
        CheckInAt = result.CheckInAt;
        CheckOutAt = result.CheckOutAt;
        WorkingMinutes = result.WorkingMinutes;
        RequiredMinutes = result.RequiredMinutes;
        LateMinutes = result.LateMinutes;
        EarlyLeaveMinutes = result.EarlyLeaveMinutes;
        OvertimeMinutes = result.OvertimeMinutes;
        NightMinutes = result.NightMinutes;
        WeekendMinutes = result.WeekendMinutes;
        HolidayMinutes = result.HolidayMinutes;
        BreakMinutes = result.BreakMinutes;
        HasMissingPunch = result.HasMissingPunch;
        IsAbsent = result.IsAbsent;
        IsHoliday = result.IsHoliday;
        IsWeekend = result.IsWeekend;
        IsOnApprovedLeave = result.IsOnApprovedLeave;
        LastCalculatedAt = calculatedAt;
    }

    /// <summary>Overlays a corrected check-in/check-out pair from an approved adjustment. Does not itself
    /// recalculate derived minutes -- the caller must re-run the engine afterward so the override is
    /// actually reflected.</summary>
    public void SetAdjustedTimes(DateTimeOffset? adjustedCheckInAt, DateTimeOffset? adjustedCheckOutAt)
    {
        AdjustedCheckInAt = adjustedCheckInAt;
        AdjustedCheckOutAt = adjustedCheckOutAt;
    }
}
