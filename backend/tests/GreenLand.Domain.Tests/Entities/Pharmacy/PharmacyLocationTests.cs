using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

public class PharmacyLocationTests
{
    private static PharmacyLocation Create(
        bool aroundTheClock = false, TimeOnly? opens = null, TimeOnly? closes = null) =>
        PharmacyLocation.Create(
            "opd", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, Guid.NewGuid(),
            operatesAroundTheClock: aroundTheClock, opensAt: opens, closesAt: closes);

    [Fact]
    public void Create_WithoutWarehouse_Throws()
    {
        // Pharmacy never owns a stock ledger, so a location with no Inventory warehouse is meaningless.
        Assert.Throws<ArgumentException>(() => PharmacyLocation.Create(
            "OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, Guid.Empty));
    }

    [Fact]
    public void Create_NormalizesCode()
    {
        Assert.Equal("OPD", Create().Code);
    }

    [Fact]
    public void Create_WithOnlyOneOpeningTime_Throws()
    {
        Assert.Throws<ArgumentException>(() => Create(opens: new TimeOnly(8, 0)));
    }

    [Fact]
    public void Create_AroundTheClock_ClearsOpeningHours()
    {
        var location = Create(aroundTheClock: true, opens: new TimeOnly(8, 0), closes: new TimeOnly(20, 0));

        Assert.Null(location.OpensAt);
        Assert.Null(location.ClosesAt);
        Assert.True(location.IsOpenAt(new TimeOnly(3, 0)));
    }

    [Theory]
    [InlineData(7, 59, false)]
    [InlineData(8, 0, true)]
    [InlineData(15, 0, true)]
    [InlineData(20, 1, false)]
    public void IsOpenAt_WithinSameDayWindow(int hour, int minute, bool expected)
    {
        var location = Create(opens: new TimeOnly(8, 0), closes: new TimeOnly(20, 0));

        Assert.Equal(expected, location.IsOpenAt(new TimeOnly(hour, minute)));
    }

    [Theory]
    [InlineData(23, 0, true)]
    [InlineData(2, 0, true)]
    [InlineData(12, 0, false)]
    public void IsOpenAt_WindowSpanningMidnight(int hour, int minute, bool expected)
    {
        var location = Create(opens: new TimeOnly(22, 0), closes: new TimeOnly(6, 0));

        Assert.Equal(expected, location.IsOpenAt(new TimeOnly(hour, minute)));
    }

    [Fact]
    public void IsOpenAt_WithNoHoursConfigured_IsClosed()
    {
        Assert.False(Create().IsOpenAt(new TimeOnly(12, 0)));
    }
}
