using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class MedicationOrderTests
{
    private static MedicationOrder CreateOrder() =>
        MedicationOrder.Create(
            Guid.NewGuid(), Guid.NewGuid(), "Amoxicillin", "500mg", MedicationRoute.Oral, "Three times daily",
            new DateOnly(2026, 1, 1), Guid.NewGuid(), MedicationSource.Outpatient);

    [Fact]
    public void Create_SetsStatusActive_AndRaisesDomainEvent()
    {
        var order = CreateOrder();

        Assert.Equal(MedicationOrderStatus.Active, order.Status);
        Assert.Single(order.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyMedicationName_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            MedicationOrder.Create(Guid.NewGuid(), Guid.NewGuid(), "", "500mg", MedicationRoute.Oral, "Daily", new DateOnly(2026, 1, 1), Guid.NewGuid(), MedicationSource.Outpatient));
    }

    [Fact]
    public void Create_WithEmptyDose_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            MedicationOrder.Create(Guid.NewGuid(), Guid.NewGuid(), "Amoxicillin", "", MedicationRoute.Oral, "Daily", new DateOnly(2026, 1, 1), Guid.NewGuid(), MedicationSource.Outpatient));
    }

    [Fact]
    public void HoldAndResume_RoundTrips()
    {
        var order = CreateOrder();

        order.Hold();
        Assert.Equal(MedicationOrderStatus.OnHold, order.Status);

        order.Resume();
        Assert.Equal(MedicationOrderStatus.Active, order.Status);
    }

    [Fact]
    public void Hold_WhenAlreadyOnHold_Throws()
    {
        var order = CreateOrder();
        order.Hold();

        Assert.Throws<InvalidOperationException>(() => order.Hold());
    }

    [Fact]
    public void Complete_FromActiveOrOnHold_Succeeds()
    {
        var order = CreateOrder();
        order.Complete();

        Assert.Equal(MedicationOrderStatus.Completed, order.Status);
    }

    [Fact]
    public void Discontinue_WithoutReason_Throws()
    {
        var order = CreateOrder();

        Assert.Throws<ArgumentException>(() => order.Discontinue(""));
    }

    [Fact]
    public void Discontinue_SetsStatusAndReason()
    {
        var order = CreateOrder();

        order.Discontinue("Adverse reaction");

        Assert.Equal(MedicationOrderStatus.Discontinued, order.Status);
        Assert.Equal("Adverse reaction", order.DiscontinuationReason);
    }

    [Fact]
    public void Discontinue_AfterCompleted_Throws()
    {
        var order = CreateOrder();
        order.Complete();

        Assert.Throws<InvalidOperationException>(() => order.Discontinue("Too late"));
    }
}
