using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

public class PharmacyOrderTests
{
    private static PharmacyOrder Create(decimal? requestedQuantity = null) =>
        PharmacyOrder.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Amoxicillin 500 mg",
            MedicationRoute.Oral, new DateOnly(2026, 6, 1), DateTimeOffset.UtcNow,
            requestedQuantity: requestedQuantity);

    private static PharmacyOrder Verified(decimal? requestedQuantity = null)
    {
        var order = Create(requestedQuantity);
        order.MarkReadyForPreparation();
        return order;
    }

    [Fact]
    public void Create_StartsReceivedAtVersionOne()
    {
        var order = Create();

        Assert.Equal(PharmacyOrderStatus.Received, order.Status);
        Assert.Equal(1, order.OrderVersion);
        Assert.Equal(0m, order.DispensedQuantity);
    }

    [Fact]
    public void Create_WithoutClinicalOrder_Throws()
    {
        Assert.Throws<ArgumentException>(() => PharmacyOrder.Create(
            Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "Amoxicillin",
            MedicationRoute.Oral, new DateOnly(2026, 6, 1), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ApplyAmendment_BumpsVersionAndReopensTheQueueEntry()
    {
        // The point of the version bump: a verification of the old text must not carry over.
        var order = Verified();

        order.ApplyAmendment(
            "Amoxicillin 250 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1),
            null, "250 mg", 250m, null, "TDS", null, OrderPriority.Routine, null);

        Assert.Equal(2, order.OrderVersion);
        Assert.Equal(PharmacyOrderStatus.Received, order.Status);
    }

    [Fact]
    public void ApplyAmendment_AfterPartialDispense_KeepsPartiallyDispensed()
    {
        var order = Verified(requestedQuantity: 30m);
        order.RecordDispensed(10m);

        order.ApplyAmendment(
            "Amoxicillin 250 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1),
            null, "250 mg", 250m, null, "TDS", null, OrderPriority.Routine, null);

        Assert.Equal(PharmacyOrderStatus.PartiallyDispensed, order.Status);
        Assert.Equal(10m, order.DispensedQuantity);
    }

    [Fact]
    public void ApplyAmendment_OnAClosedOrder_Throws()
    {
        var order = Verified(requestedQuantity: 10m);
        order.RecordDispensed(10m);

        Assert.Throws<InvalidOperationException>(() => order.ApplyAmendment(
            "Amoxicillin 250 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1),
            null, "250 mg", 250m, null, "TDS", null, OrderPriority.Routine, null));
    }

    [Fact]
    public void RecordDispensed_ReachingTheRequestedQuantity_CompletesTheOrder()
    {
        var order = Verified(requestedQuantity: 20m);

        order.RecordDispensed(20m);

        Assert.Equal(PharmacyOrderStatus.Dispensed, order.Status);
        Assert.Equal(0m, order.RemainingQuantity);
    }

    [Fact]
    public void RecordDispensed_BelowTheRequestedQuantity_LeavesARemainder()
    {
        var order = Verified(requestedQuantity: 20m);

        order.RecordDispensed(8m);

        Assert.Equal(PharmacyOrderStatus.PartiallyDispensed, order.Status);
        Assert.Equal(12m, order.RemainingQuantity);
    }

    [Fact]
    public void RecordDispensed_WithNoRequestedQuantity_NeverCompletes()
    {
        // A continuing inpatient order has no total, so nothing can say the supply is finished.
        var order = Verified();

        order.RecordDispensed(5m);

        Assert.Equal(PharmacyOrderStatus.PartiallyDispensed, order.Status);
        Assert.Null(order.RemainingQuantity);
    }

    [Fact]
    public void ReverseDispensed_MoreThanDispensed_Throws()
    {
        var order = Verified(requestedQuantity: 20m);
        order.RecordDispensed(5m);

        Assert.Throws<InvalidOperationException>(() => order.ReverseDispensed(6m));
    }

    [Fact]
    public void ReverseDispensed_BackToZero_ReturnsTheOrderToPreparation()
    {
        var order = Verified(requestedQuantity: 20m);
        order.RecordDispensed(5m);

        order.ReverseDispensed(5m);

        Assert.Equal(0m, order.DispensedQuantity);
        Assert.Equal(PharmacyOrderStatus.ReadyForPreparation, order.Status);
    }

    [Fact]
    public void Cancel_AfterAPartialDispense_KeepsWhatWasAlreadyDispensed()
    {
        // Cancelling the clinical order stops future supply; it does not un-happen the doses given.
        var order = Verified(requestedQuantity: 20m);
        order.RecordDispensed(5m);

        order.Cancel();

        Assert.Equal(PharmacyOrderStatus.PartiallyDispensed, order.Status);
        Assert.Equal(5m, order.DispensedQuantity);
    }

    [Fact]
    public void Cancel_BeforeAnyDispense_CancelsTheOrder()
    {
        var order = Create();

        order.Cancel();

        Assert.Equal(PharmacyOrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void MarkPrepared_FromReceived_Throws()
    {
        var order = Create();

        Assert.Throws<InvalidOperationException>(order.MarkPrepared);
    }

    [Theory]
    [InlineData(PharmacyOrderStatus.Received, false)]
    [InlineData(PharmacyOrderStatus.UnderReview, false)]
    [InlineData(PharmacyOrderStatus.WaitingForClarification, false)]
    [InlineData(PharmacyOrderStatus.ReadyForPreparation, true)]
    [InlineData(PharmacyOrderStatus.Prepared, true)]
    [InlineData(PharmacyOrderStatus.PartiallyDispensed, true)]
    public void AllowsDispensing_OnlyOnceCleared(PharmacyOrderStatus status, bool expected)
    {
        var order = Create(requestedQuantity: 20m);

        switch (status)
        {
            case PharmacyOrderStatus.UnderReview:
                order.MarkUnderReview();
                break;
            case PharmacyOrderStatus.WaitingForClarification:
                order.MarkAwaitingClarification();
                break;
            case PharmacyOrderStatus.ReadyForPreparation:
                order.MarkReadyForPreparation();
                break;
            case PharmacyOrderStatus.Prepared:
                order.MarkReadyForPreparation();
                order.MarkPrepared();
                break;
            case PharmacyOrderStatus.PartiallyDispensed:
                order.MarkReadyForPreparation();
                order.RecordDispensed(1m);
                break;
        }

        Assert.Equal(expected, order.AllowsDispensing);
    }
}
