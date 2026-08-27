using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class CarePlanTests
{
    private static CarePlan CreatePlan() =>
        CarePlan.Create(Guid.NewGuid(), "Impaired skin integrity", "Wound closure within 6 weeks", "Reposition every 2 hours", Guid.NewGuid());

    [Fact]
    public void Create_SetsStatusActive_AndRaisesDomainEvent()
    {
        var carePlan = CreatePlan();

        Assert.Equal(CarePlanStatus.Active, carePlan.Status);
        Assert.Single(carePlan.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyGoal_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CarePlan.Create(Guid.NewGuid(), "Impaired skin integrity", "", "Reposition every 2 hours", Guid.NewGuid()));
    }

    [Fact]
    public void RecordProgress_WhileActive_Succeeds()
    {
        var carePlan = CreatePlan();

        carePlan.RecordProgress("Wound size reduced by 30%");

        Assert.Equal("Wound size reduced by 30%", carePlan.Progress);
    }

    [Fact]
    public void RecordProgress_WithEmptyProgress_Throws()
    {
        var carePlan = CreatePlan();

        Assert.Throws<ArgumentException>(() => carePlan.RecordProgress(""));
    }

    [Fact]
    public void Close_ToAchieved_SetsStatusAndOutcome()
    {
        var carePlan = CreatePlan();

        carePlan.Close(CarePlanStatus.Achieved, "Wound fully healed");

        Assert.Equal(CarePlanStatus.Achieved, carePlan.Status);
        Assert.Equal("Wound fully healed", carePlan.Outcome);
        Assert.Equal(2, carePlan.DomainEvents.Count);
    }

    [Fact]
    public void Close_ToActive_Throws()
    {
        var carePlan = CreatePlan();

        Assert.Throws<ArgumentException>(() => carePlan.Close(CarePlanStatus.Active, null));
    }

    [Fact]
    public void Close_Twice_Throws()
    {
        var carePlan = CreatePlan();
        carePlan.Close(CarePlanStatus.Achieved, "Done");

        Assert.Throws<InvalidOperationException>(() => carePlan.Close(CarePlanStatus.Discontinued, null));
    }

    [Fact]
    public void RecordProgress_AfterClosed_Throws()
    {
        var carePlan = CreatePlan();
        carePlan.Close(CarePlanStatus.Discontinued, null);

        Assert.Throws<InvalidOperationException>(() => carePlan.RecordProgress("More progress"));
    }
}
