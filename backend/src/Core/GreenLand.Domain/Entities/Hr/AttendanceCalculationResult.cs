namespace GreenLand.Domain.Entities.Hr;

/// <summary>The output of <see cref="AttendanceCalculator.Calculate"/> -- everything an <see cref="AttendanceRecord"/> needs to apply for one employee/day.</summary>
public sealed record AttendanceCalculationResult(
    Guid? ShiftId,
    DateTimeOffset? CheckInAt,
    DateTimeOffset? CheckOutAt,
    int WorkingMinutes,
    int RequiredMinutes,
    int LateMinutes,
    int EarlyLeaveMinutes,
    int OvertimeMinutes,
    int NightMinutes,
    int WeekendMinutes,
    int HolidayMinutes,
    int BreakMinutes,
    bool HasMissingPunch,
    bool IsAbsent,
    bool IsHoliday,
    bool IsWeekend,
    bool IsOnApprovedLeave = false);
