using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

/// <summary>
/// Covers the P0 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md)
/// that overtime/night/weekend/holiday premiums stacked without restriction -- the same worked minutes could
/// be paid multiple times over. Spec §18.2: "prevent double counting the same time as multiple incompatible
/// premiums unless explicitly allowed." Holiday and Weekend are the same underlying "non-working day"
/// classification under two names, so they're made mutually exclusive (Holiday wins); Night is a genuinely
/// separate axis (time-of-day, not type-of-day) and stays free to stack with either.
/// </summary>
public sealed class AttendanceCalculatorTests
{
    private static Shift CreateDayShift() => Shift.Create(
        Guid.NewGuid(), "SH1", "Day Shift", ShiftType.Morning,
        new TimeOnly(8, 0), new TimeOnly(16, 0), crossesMidnight: false,
        breakMinutes: 0, gracePeriodMinutes: 0, minimumHours: 8m, maximumHours: 12m,
        nightWindowStart: new TimeOnly(22, 0), nightWindowEnd: new TimeOnly(6, 0));

    private static Shift CreateEveningShift() => Shift.Create(
        Guid.NewGuid(), "SH2", "Evening Shift", ShiftType.Evening,
        new TimeOnly(21, 0), new TimeOnly(23, 0), crossesMidnight: false,
        breakMinutes: 0, gracePeriodMinutes: 0, minimumHours: 2m, maximumHours: 4m,
        nightWindowStart: new TimeOnly(22, 0), nightWindowEnd: new TimeOnly(6, 0));

    [Fact]
    public void Calculate_HolidayThatIsAlsoAWeekendDay_PaysHolidayOnlyNotBoth()
    {
        var shift = CreateDayShift();
        // A Friday (the shift's own WeekendDay1) that is also marked a public holiday.
        var friday = new DateOnly(2026, 10, 2);
        Assert.Equal(DayOfWeek.Friday, friday.DayOfWeek);

        var checkIn = new DateTimeOffset(friday.ToDateTime(new TimeOnly(8, 0)), TimeSpan.Zero);
        var checkOut = new DateTimeOffset(friday.ToDateTime(new TimeOnly(16, 0)), TimeSpan.Zero);

        var result = AttendanceCalculator.Calculate(friday, shift, [], isHoliday: true, TimeZoneInfo.Utc, checkIn, checkOut);

        Assert.True(result.WorkingMinutes > 0);
        Assert.Equal(result.WorkingMinutes, result.HolidayMinutes);
        Assert.Equal(0, result.WeekendMinutes);
        // The calendar fact itself is untouched -- only the pay bucket is exclusive.
        Assert.True(result.IsWeekend);
        Assert.True(result.IsHoliday);
    }

    [Fact]
    public void Calculate_OrdinaryWeekendDay_StillPaysWeekendPremiumWhenNotAHoliday()
    {
        var shift = CreateDayShift();
        var friday = new DateOnly(2026, 10, 2);

        var checkIn = new DateTimeOffset(friday.ToDateTime(new TimeOnly(8, 0)), TimeSpan.Zero);
        var checkOut = new DateTimeOffset(friday.ToDateTime(new TimeOnly(16, 0)), TimeSpan.Zero);

        var result = AttendanceCalculator.Calculate(friday, shift, [], isHoliday: false, TimeZoneInfo.Utc, checkIn, checkOut);

        Assert.Equal(result.WorkingMinutes, result.WeekendMinutes);
        Assert.Equal(0, result.HolidayMinutes);
    }

    [Fact]
    public void Calculate_HolidayNightShift_StacksNightWithHoliday()
    {
        var shift = CreateEveningShift();
        // A Wednesday (not the shift's weekend) marked a public holiday, worked 21:00-23:00 -- one hour of
        // which (22:00-23:00) falls inside the shift's night window.
        var wednesday = new DateOnly(2026, 9, 30);
        Assert.Equal(DayOfWeek.Wednesday, wednesday.DayOfWeek);

        var checkIn = new DateTimeOffset(wednesday.ToDateTime(new TimeOnly(21, 0)), TimeSpan.Zero);
        var checkOut = new DateTimeOffset(wednesday.ToDateTime(new TimeOnly(23, 0)), TimeSpan.Zero);

        var result = AttendanceCalculator.Calculate(wednesday, shift, [], isHoliday: true, TimeZoneInfo.Utc, checkIn, checkOut);

        Assert.Equal(result.WorkingMinutes, result.HolidayMinutes);
        Assert.Equal(60, result.NightMinutes);
        Assert.Equal(0, result.WeekendMinutes);
    }

    [Fact]
    public void Calculate_WeekendNightShift_StacksNightWithWeekendWhenNotAHoliday()
    {
        var shift = CreateEveningShift();
        var friday = new DateOnly(2026, 10, 2);

        var checkIn = new DateTimeOffset(friday.ToDateTime(new TimeOnly(21, 0)), TimeSpan.Zero);
        var checkOut = new DateTimeOffset(friday.ToDateTime(new TimeOnly(23, 0)), TimeSpan.Zero);

        var result = AttendanceCalculator.Calculate(friday, shift, [], isHoliday: false, TimeZoneInfo.Utc, checkIn, checkOut);

        Assert.Equal(result.WorkingMinutes, result.WeekendMinutes);
        Assert.Equal(60, result.NightMinutes);
        Assert.Equal(0, result.HolidayMinutes);
    }

    [Fact]
    public void Calculate_WeekendClassificationComesFromExplicitCalendarParametersNotTheShift()
    {
        // Spec §46.1: two shifts at the same facility must never disagree on the weekend, so the calculator
        // no longer reads weekend days off the shift at all -- the caller (AttendanceRecalculationRunner,
        // via WorkCalendarResolver) always supplies them explicitly. A Friday is only a weekend day here
        // because it's passed in, not because of anything on the shift itself.
        var shift = CreateDayShift();
        var friday = new DateOnly(2026, 10, 2);
        Assert.Equal(DayOfWeek.Friday, friday.DayOfWeek);

        var checkIn = new DateTimeOffset(friday.ToDateTime(new TimeOnly(8, 0)), TimeSpan.Zero);
        var checkOut = new DateTimeOffset(friday.ToDateTime(new TimeOnly(16, 0)), TimeSpan.Zero);

        var resultUnderSundayMondayCalendar = AttendanceCalculator.Calculate(
            friday, shift, [], isHoliday: false, TimeZoneInfo.Utc, checkIn, checkOut,
            weekendDay1: DayOfWeek.Sunday, weekendDay2: DayOfWeek.Monday);

        Assert.False(resultUnderSundayMondayCalendar.IsWeekend);
        Assert.Equal(0, resultUnderSundayMondayCalendar.WeekendMinutes);

        var resultUnderFridaySaturdayCalendar = AttendanceCalculator.Calculate(
            friday, shift, [], isHoliday: false, TimeZoneInfo.Utc, checkIn, checkOut,
            weekendDay1: DayOfWeek.Friday, weekendDay2: DayOfWeek.Saturday);

        Assert.True(resultUnderFridaySaturdayCalendar.IsWeekend);
        Assert.Equal(resultUnderFridaySaturdayCalendar.WorkingMinutes, resultUnderFridaySaturdayCalendar.WeekendMinutes);
    }
}
