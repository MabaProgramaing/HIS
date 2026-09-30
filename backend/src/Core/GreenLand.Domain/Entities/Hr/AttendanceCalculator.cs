namespace GreenLand.Domain.Entities.Hr;

/// <summary>The Attendance Engine (spec §34) -- a pure, stateless calculation with no repository/I-O
/// access of its own, so the caller is always responsible for fetching the shift, the raw punches already
/// scoped to the right window, whether the date is a holiday, and which days count as the weekend (spec
/// §46.1: a real per-facility calendar via <c>WorkCalendarResolver</c>, not a per-shift field -- the
/// <c>weekendDay1</c>/<c>weekendDay2</c> defaults here only cover callers, such as domain tests, that
/// never resolve a calendar at all). Documented v1 simplifications: break
/// duration always uses the shift's configured <see cref="Shift.BreakMinutes"/> rather than measured
/// Break-Start/Break-End punch pairs, and a day that is a weekend or holiday counts its entire worked
/// duration toward that bucket rather than splitting minutes at the boundary.
///
/// Premium-pay mutual exclusion (spec §18.2: "prevent double counting the same time as multiple
/// incompatible premiums unless explicitly allowed"): <see cref="AttendanceCalculationResult.HolidayMinutes"/>
/// takes precedence over <see cref="AttendanceCalculationResult.WeekendMinutes"/> -- a day that is both a
/// public holiday and the employee's weekend pays holiday premium only, since a holiday is a stronger
/// classification of the same underlying "non-working day" concept, not a genuinely separate burden.
/// <see cref="AttendanceCalculationResult.NightMinutes"/> stays orthogonal and can stack with either, since
/// working unsociable hours is a real, separate burden from working a non-working day -- the spec's own
/// "unless explicitly allowed" carve-out. A fully policy-configurable premium-compatibility matrix (so a
/// deployment could choose different rules) is a real but separate, larger feature than this hardcoded
/// default; not attempted here.</summary>
public static class AttendanceCalculator
{
    public static AttendanceCalculationResult Calculate(
        DateOnly attendanceDate,
        Shift? shift,
        IReadOnlyList<RawAttendanceTransaction> punchesInWindow,
        bool isHoliday,
        TimeZoneInfo timeZone,
        DateTimeOffset? adjustedCheckInAt,
        DateTimeOffset? adjustedCheckOutAt,
        bool isOnApprovedLeave = false,
        DayOfWeek weekendDay1 = DayOfWeek.Friday,
        DayOfWeek? weekendDay2 = DayOfWeek.Saturday)
    {
        // The pairing rule, stated because HIS-192 had to establish it before it could decide whether a
        // replayed punch corrupts a day: a day is the EARLIEST check-in and the LATEST check-out in the
        // window, and worked time is the distance between those two instants. It is not a sum of
        // in/out intervals. A consequence worth knowing: a duplicated punch -- the same employee, instant
        // and type arriving twice -- collapses here and changes no computed minute.
        var rawCheckIn = punchesInWindow
            .Where(p => p.PunchType == PunchType.CheckIn)
            .OrderBy(p => p.PunchTimestamp)
            .FirstOrDefault();

        var rawCheckOut = punchesInWindow
            .Where(p => p.PunchType == PunchType.CheckOut)
            .OrderByDescending(p => p.PunchTimestamp)
            .FirstOrDefault();

        var effectiveCheckInAt = adjustedCheckInAt ?? rawCheckIn?.PunchTimestamp;
        var effectiveCheckOutAt = adjustedCheckOutAt ?? rawCheckOut?.PunchTimestamp;

        var localMidnight = attendanceDate.ToDateTime(TimeOnly.MinValue);

        DateTime? checkInLocal = effectiveCheckInAt is null ? null : TimeZoneInfo.ConvertTime(effectiveCheckInAt.Value, timeZone).DateTime;
        DateTime? checkOutLocal = effectiveCheckOutAt is null ? null : TimeZoneInfo.ConvertTime(effectiveCheckOutAt.Value, timeZone).DateTime;

        var isWeekend = shift is not null && (attendanceDate.DayOfWeek == weekendDay1 || attendanceDate.DayOfWeek == weekendDay2);
        var hasMissingPunch = shift is not null && checkInLocal.HasValue != checkOutLocal.HasValue && !isOnApprovedLeave;
        var isAbsent = shift is not null && checkInLocal is null && checkOutLocal is null && !isOnApprovedLeave;

        var breakMinutes = shift is not null && checkInLocal.HasValue && checkOutLocal.HasValue ? shift.BreakMinutes : 0;

        var workingMinutes = 0;
        if (checkInLocal.HasValue && checkOutLocal.HasValue && checkOutLocal > checkInLocal)
        {
            var grossMinutes = (int)(checkOutLocal.Value - checkInLocal.Value).TotalMinutes;
            workingMinutes = Math.Max(0, grossMinutes - breakMinutes);
        }

        var requiredMinutes = shift is not null ? (int)(shift.MinimumHours * 60) : 0;
        var overtimeMinutes = Math.Max(0, workingMinutes - requiredMinutes);

        var lateMinutes = 0;
        var earlyLeaveMinutes = 0;
        var nightMinutes = 0;

        if (shift is not null)
        {
            var expectedStartLocal = localMidnight.Add(shift.StartTime.ToTimeSpan());
            var shiftSpan = shift.CrossesMidnight
                ? shift.EndTime.ToTimeSpan() + TimeSpan.FromDays(1) - shift.StartTime.ToTimeSpan()
                : shift.EndTime.ToTimeSpan() - shift.StartTime.ToTimeSpan();
            var expectedEndLocal = expectedStartLocal + shiftSpan;
            var grace = TimeSpan.FromMinutes(shift.GracePeriodMinutes);

            if (checkInLocal.HasValue)
            {
                lateMinutes = Math.Max(0, (int)(checkInLocal.Value - (expectedStartLocal + grace)).TotalMinutes);
            }

            if (checkOutLocal.HasValue)
            {
                earlyLeaveMinutes = Math.Max(0, (int)(expectedEndLocal - checkOutLocal.Value).TotalMinutes);
            }

            if (shift.NightWindowStart is not null && shift.NightWindowEnd is not null && checkInLocal.HasValue && checkOutLocal.HasValue)
            {
                var nightStartLocal = localMidnight.Add(shift.NightWindowStart.Value.ToTimeSpan());
                var nightSpan = shift.NightWindowEnd.Value < shift.NightWindowStart.Value
                    ? shift.NightWindowEnd.Value.ToTimeSpan() + TimeSpan.FromDays(1) - shift.NightWindowStart.Value.ToTimeSpan()
                    : shift.NightWindowEnd.Value.ToTimeSpan() - shift.NightWindowStart.Value.ToTimeSpan();
                var nightEndLocal = nightStartLocal + nightSpan;

                var overlapStart = checkInLocal.Value > nightStartLocal ? checkInLocal.Value : nightStartLocal;
                var overlapEnd = checkOutLocal.Value < nightEndLocal ? checkOutLocal.Value : nightEndLocal;

                if (overlapEnd > overlapStart)
                {
                    nightMinutes = (int)(overlapEnd - overlapStart).TotalMinutes;
                }
            }
        }

        // Holiday takes precedence over Weekend for pay purposes -- see the class doc comment.
        var weekendMinutes = isWeekend && !isHoliday ? workingMinutes : 0;
        var holidayMinutes = isHoliday ? workingMinutes : 0;

        return new AttendanceCalculationResult(
            shift?.Id,
            effectiveCheckInAt,
            effectiveCheckOutAt,
            workingMinutes,
            requiredMinutes,
            lateMinutes,
            earlyLeaveMinutes,
            overtimeMinutes,
            nightMinutes,
            weekendMinutes,
            holidayMinutes,
            breakMinutes,
            hasMissingPunch,
            isAbsent,
            isHoliday,
            isWeekend,
            isOnApprovedLeave);
    }
}
