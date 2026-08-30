using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class FacilityTests
{
    [Fact]
    public void Create_WithValidCurrency_NormalizesToUpperInvariant()
    {
        var facility = Facility.Create(Guid.NewGuid(), "FAC-1", "Main Hospital", FacilityType.Hospital, currency: "usd");

        Assert.Equal("USD", facility.Currency);
    }

    [Fact]
    public void Create_WithInvalidCurrencyLength_Throws()
    {
        Assert.Throws<ArgumentException>(() => Facility.Create(Guid.NewGuid(), "FAC-2", "Main Hospital", FacilityType.Hospital, currency: "US"));
    }

    [Fact]
    public void Create_WithNoCurrency_LeavesItNull()
    {
        var facility = Facility.Create(Guid.NewGuid(), "FAC-3", "Main Hospital", FacilityType.Hospital);

        Assert.Null(facility.Currency);
    }

    [Fact]
    public void Update_WithValidCurrency_NormalizesToUpperInvariant()
    {
        var facility = Facility.Create(Guid.NewGuid(), "FAC-4", "Main Hospital", FacilityType.Hospital);

        facility.Update("Main Hospital", FacilityType.Hospital, null, null, null, null, null, "eur");

        Assert.Equal("EUR", facility.Currency);
    }

    [Fact]
    public void Update_WithInvalidCurrencyLength_Throws()
    {
        var facility = Facility.Create(Guid.NewGuid(), "FAC-5", "Main Hospital", FacilityType.Hospital);

        Assert.Throws<ArgumentException>(() => facility.Update("Main Hospital", FacilityType.Hospital, null, null, null, null, null, "EURO"));
    }
}
