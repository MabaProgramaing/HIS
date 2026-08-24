using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ClinicalOrderTests
{
    private static ClinicalOrder CreateOrder() =>
        ClinicalOrder.Create(
            Guid.NewGuid(), Guid.NewGuid(), OrderType.Laboratory, OrderPriority.Routine, Guid.NewGuid(), "Rule out infection", DateTimeOffset.UtcNow);

    [Fact]
    public void Create_SetsStatusPlaced_AndRaisesDomainEvent()
    {
        var order = CreateOrder();

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Single(order.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyClinicalIndication_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ClinicalOrder.Create(Guid.NewGuid(), Guid.NewGuid(), OrderType.Laboratory, OrderPriority.Routine, Guid.NewGuid(), "", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void FullForwardLifecycle_Succeeds()
    {
        var order = CreateOrder();

        order.Accept();
        Assert.Equal(OrderStatus.Accepted, order.Status);

        order.Schedule();
        Assert.Equal(OrderStatus.Scheduled, order.Status);

        order.StartProgress();
        Assert.Equal(OrderStatus.InProgress, order.Status);

        order.Complete();
        Assert.Equal(OrderStatus.Completed, order.Status);

        order.MarkResulted();
        Assert.Equal(OrderStatus.Resulted, order.Status);
    }

    [Fact]
    public void Schedule_CanSkipAccepted_DirectlyFromPlaced()
    {
        var order = CreateOrder();

        order.Schedule();

        Assert.Equal(OrderStatus.Scheduled, order.Status);
    }

    [Fact]
    public void Complete_BeforeInProgress_Throws()
    {
        var order = CreateOrder();

        Assert.Throws<InvalidOperationException>(() => order.Complete());
    }

    [Fact]
    public void Cancel_WithoutReason_Throws()
    {
        var order = CreateOrder();

        Assert.Throws<ArgumentException>(() => order.Cancel(""));
    }

    [Fact]
    public void Cancel_SetsStatusAndReason()
    {
        var order = CreateOrder();

        order.Cancel("Patient declined");

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal("Patient declined", order.CancellationReason);
    }

    [Fact]
    public void Cancel_AfterCompleted_Throws()
    {
        var order = CreateOrder();
        order.Accept();
        order.Schedule();
        order.StartProgress();
        order.Complete();

        Assert.Throws<InvalidOperationException>(() => order.Cancel("Too late"));
    }

    [Fact]
    public void Discontinue_SetsStatusAndReason()
    {
        var order = CreateOrder();
        order.Accept();

        order.Discontinue("No longer indicated");

        Assert.Equal(OrderStatus.Discontinued, order.Status);
        Assert.Equal("No longer indicated", order.CancellationReason);
    }
}
