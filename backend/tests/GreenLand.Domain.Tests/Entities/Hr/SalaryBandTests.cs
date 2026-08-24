using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class SalaryBandTests
{
    [Fact]
    public void Create_WithValidRange_Succeeds()
    {
        var band = SalaryBand.Create(Guid.NewGuid(), null, 1000m, 1500m, 2000m);

        Assert.Equal(1000m, band.MinSalary);
        Assert.Equal(1500m, band.MidSalary);
        Assert.Equal(2000m, band.MaxSalary);
        Assert.True(band.IsActive);
    }

    [Fact]
    public void Create_WithMidpointBelowMinimum_Throws()
    {
        Assert.Throws<ArgumentException>(() => SalaryBand.Create(Guid.NewGuid(), null, 1000m, 900m, 2000m));
    }

    [Fact]
    public void Create_WithMidpointAboveMaximum_Throws()
    {
        Assert.Throws<ArgumentException>(() => SalaryBand.Create(Guid.NewGuid(), null, 1000m, 2500m, 2000m));
    }

    [Fact]
    public void Create_WithMaxBelowMin_Throws()
    {
        Assert.Throws<ArgumentException>(() => SalaryBand.Create(Guid.NewGuid(), null, 2000m, 2000m, 1000m));
    }

    [Fact]
    public void Create_WithNegativeMinimum_Throws()
    {
        Assert.Throws<ArgumentException>(() => SalaryBand.Create(Guid.NewGuid(), null, -100m, 500m, 1000m));
    }

    [Fact]
    public void Create_WithEmptyJobGrade_Throws()
    {
        Assert.Throws<ArgumentException>(() => SalaryBand.Create(Guid.Empty, null, 1000m, 1500m, 2000m));
    }

    [Fact]
    public void UpdateRange_WithInvalidRange_Throws()
    {
        var band = SalaryBand.Create(Guid.NewGuid(), null, 1000m, 1500m, 2000m);

        Assert.Throws<ArgumentException>(() => band.UpdateRange(1000m, 2500m, 2000m));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var band = SalaryBand.Create(Guid.NewGuid(), null, 1000m, 1500m, 2000m);

        band.Deactivate();

        Assert.False(band.IsActive);
    }
}
