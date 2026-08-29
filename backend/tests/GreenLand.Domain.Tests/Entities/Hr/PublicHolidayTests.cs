using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PublicHolidayTests
{
    [Fact]
    public void Create_SetsFieldsAndIsActive()
    {
        var date = new DateOnly(2026, 1, 1);

        var holiday = PublicHoliday.Create(null, date, "New Year's Day", HolidayType.Public);

        Assert.Equal(date, holiday.HolidayDate);
        Assert.Equal("New Year's Day", holiday.Name);
        Assert.Equal(HolidayType.Public, holiday.Type);
        Assert.True(holiday.IsActive);
    }

    [Fact]
    public void Create_WithBlankName_Throws()
    {
        Assert.Throws<ArgumentException>(() => PublicHoliday.Create(null, new DateOnly(2026, 1, 1), "  ", HolidayType.Public));
    }

    [Fact]
    public void Update_ChangesNameAndType_ButNeverTheDate()
    {
        // Spec §46.1: no effective-date range/versioning for historical reproducibility -- a "correction"
        // must never silently move which calendar date is a holiday out from under already-calculated
        // attendance/payroll.
        var holiday = PublicHoliday.Create(null, new DateOnly(2026, 1, 1), "New Years", HolidayType.Public);

        holiday.Update("New Year's Day", HolidayType.Company);

        Assert.Equal(new DateOnly(2026, 1, 1), holiday.HolidayDate);
        Assert.Equal("New Year's Day", holiday.Name);
        Assert.Equal(HolidayType.Company, holiday.Type);
    }

    [Fact]
    public void Update_WithBlankName_Throws()
    {
        var holiday = PublicHoliday.Create(null, new DateOnly(2026, 1, 1), "New Years", HolidayType.Public);

        Assert.Throws<ArgumentException>(() => holiday.Update("  ", HolidayType.Public));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var holiday = PublicHoliday.Create(null, new DateOnly(2026, 1, 1), "New Years", HolidayType.Public);

        holiday.Deactivate();

        Assert.False(holiday.IsActive);
    }
}
