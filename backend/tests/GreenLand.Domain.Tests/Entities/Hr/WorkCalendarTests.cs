using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class WorkCalendarTests
{
    [Fact]
    public void Create_SetsEffectiveFromAndIsActive()
    {
        var effectiveFrom = new DateOnly(2026, 1, 1);

        var calendar = WorkCalendar.Create(null, effectiveFrom, DayOfWeek.Friday, DayOfWeek.Saturday);

        Assert.Equal(effectiveFrom, calendar.EffectiveFrom);
        Assert.True(calendar.IsActive);
        Assert.Equal(DayOfWeek.Friday, calendar.WeekendDay1);
        Assert.Equal(DayOfWeek.Saturday, calendar.WeekendDay2);
    }

    [Fact]
    public void Create_WithNullSecondWeekendDay_Succeeds()
    {
        var calendar = WorkCalendar.Create(null, new DateOnly(2026, 1, 1), DayOfWeek.Sunday, null);

        Assert.Equal(DayOfWeek.Sunday, calendar.WeekendDay1);
        Assert.Null(calendar.WeekendDay2);
    }

    [Fact]
    public void Create_WithSameDayTwice_Throws()
    {
        Assert.Throws<ArgumentException>(() => WorkCalendar.Create(null, new DateOnly(2026, 1, 1), DayOfWeek.Friday, DayOfWeek.Friday));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var calendar = WorkCalendar.Create(null, new DateOnly(2026, 1, 1), DayOfWeek.Friday, DayOfWeek.Saturday);

        calendar.Deactivate();

        Assert.False(calendar.IsActive);
    }
}
