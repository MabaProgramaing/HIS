using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class SalaryStepTests
{
    [Fact]
    public void Create_WithValidData_Succeeds()
    {
        var step = SalaryStep.Create(Guid.NewGuid(), 1, 1200m);

        Assert.Equal(1, step.StepNumber);
        Assert.Equal(1200m, step.Amount);
        Assert.True(step.IsActive);
    }

    [Fact]
    public void Create_WithZeroStepNumber_Throws()
    {
        Assert.Throws<ArgumentException>(() => SalaryStep.Create(Guid.NewGuid(), 0, 1200m));
    }

    [Fact]
    public void Create_WithNegativeAmount_Throws()
    {
        Assert.Throws<ArgumentException>(() => SalaryStep.Create(Guid.NewGuid(), 1, -1m));
    }

    [Fact]
    public void UpdateAmount_WithNegativeAmount_Throws()
    {
        var step = SalaryStep.Create(Guid.NewGuid(), 1, 1200m);

        Assert.Throws<ArgumentException>(() => step.UpdateAmount(-5m));
    }

    [Fact]
    public void UpdateAmount_WithValidAmount_UpdatesAmount()
    {
        var step = SalaryStep.Create(Guid.NewGuid(), 1, 1200m);

        step.UpdateAmount(1300m);

        Assert.Equal(1300m, step.Amount);
    }
}
