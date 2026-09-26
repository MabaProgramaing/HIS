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
        order.MarkReadyForPreparation(DateTimeOffset.UtcNow);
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
    public void Amend_ReturnsTheNextVersionAndFreezesThisOne()
    {
        // The point of a version rather than an edit: a verification of the old text cannot carry
        // over, and the old text is still there to read.
        var order = Verified();

        var next = order.Amend(
            DateTimeOffset.UtcNow,
            "Amoxicillin 250 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1),
            null, "250 mg", 250m, null, "TDS", null, OrderPriority.Routine, null);

        Assert.Equal(2, next.OrderVersion);
        Assert.Equal(PharmacyOrderStatus.Received, next.Status);
        Assert.True(next.IsCurrentVersion);
        Assert.Equal(order.Id, next.SupersedesPharmacyOrderId);
        Assert.Equal(order.MedicationOrderId, next.MedicationOrderId);

        Assert.Equal(1, order.OrderVersion);
        Assert.False(order.IsCurrentVersion);
        Assert.Equal(PharmacyOrderStatus.Superseded, order.Status);
    }

    [Fact]
    public void Amend_AfterAPartialDispense_LeavesTheDispensesOnThePreviousVersion()
    {
        var order = Verified(requestedQuantity: 30m);
        order.RecordDispensed(10m, DateTimeOffset.UtcNow);

        var next = order.Amend(
            DateTimeOffset.UtcNow,
            "Amoxicillin 250 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1),
            null, "250 mg", 250m, null, "TDS", null, OrderPriority.Routine, null);

        // What was given was given under the previous text, and stays counted against it.
        Assert.Equal(10m, order.DispensedQuantity);
        Assert.Equal(0m, next.DispensedQuantity);
        Assert.Equal(30m, next.RequestedQuantity);
    }

    [Fact]
    public void Amend_OnAClosedOrder_Throws()
    {
        var order = Verified(requestedQuantity: 10m);
        order.RecordDispensed(10m, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => order.Amend(
            DateTimeOffset.UtcNow,
            "Amoxicillin 250 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1),
            null, "250 mg", 250m, null, "TDS", null, OrderPriority.Routine, null));
    }

    [Fact]
    public void Discontinue_AfterAPartialDispense_StopsFutureSupplyAndKeepsWhatWasGiven()
    {
        var order = Verified(requestedQuantity: 20m);
        order.RecordDispensed(5m, DateTimeOffset.UtcNow);

        order.Discontinue(DateTimeOffset.UtcNow, "Rash");

        Assert.Equal(PharmacyOrderStatus.Discontinued, order.Status);
        Assert.Equal(5m, order.DispensedQuantity);
        Assert.Equal("Rash", order.AmendmentReason);
        Assert.False(order.AllowsDispensing);
    }

    [Fact]
    public void Resume_PutsTheOrderBackWhereTheHoldFoundIt()
    {
        var order = Verified();
        order.MarkReadyForPreparation(DateTimeOffset.UtcNow);

        order.HoldForPrescriber(DateTimeOffset.UtcNow);
        Assert.Equal(PharmacyOrderStatus.OnHold, order.Status);

        order.Resume(DateTimeOffset.UtcNow);

        Assert.Equal(PharmacyOrderStatus.ReadyForPreparation, order.Status);
        Assert.Null(order.StatusBeforeHold);
    }

    [Fact]
    public void RecordDispensed_ReachingTheRequestedQuantity_CompletesTheOrder()
    {
        var order = Verified(requestedQuantity: 20m);

        order.RecordDispensed(20m, DateTimeOffset.UtcNow);

        Assert.Equal(PharmacyOrderStatus.Dispensed, order.Status);
        Assert.Equal(0m, order.RemainingQuantity);
    }

    [Fact]
    public void RecordDispensed_BelowTheRequestedQuantity_LeavesARemainder()
    {
        var order = Verified(requestedQuantity: 20m);

        order.RecordDispensed(8m, DateTimeOffset.UtcNow);

        Assert.Equal(PharmacyOrderStatus.PartiallyDispensed, order.Status);
        Assert.Equal(12m, order.RemainingQuantity);
    }

    [Fact]
    public void RecordDispensed_WithNoRequestedQuantity_NeverCompletes()
    {
        // A continuing inpatient order has no total, so nothing can say the supply is finished.
        var order = Verified();

        order.RecordDispensed(5m, DateTimeOffset.UtcNow);

        Assert.Equal(PharmacyOrderStatus.PartiallyDispensed, order.Status);
        Assert.Null(order.RemainingQuantity);
    }

    [Fact]
    public void ReverseDispensed_MoreThanDispensed_Throws()
    {
        var order = Verified(requestedQuantity: 20m);
        order.RecordDispensed(5m, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => order.ReverseDispensed(6m, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ReverseDispensed_BackToZero_ReturnsTheOrderToPreparation()
    {
        var order = Verified(requestedQuantity: 20m);
        order.RecordDispensed(5m, DateTimeOffset.UtcNow);

        order.ReverseDispensed(5m, DateTimeOffset.UtcNow);

        Assert.Equal(0m, order.DispensedQuantity);
        Assert.Equal(PharmacyOrderStatus.ReadyForPreparation, order.Status);
    }

    [Fact]
    public void Cancel_AfterAPartialDispense_KeepsWhatWasAlreadyDispensed()
    {
        // Cancelling the clinical order stops future supply; it does not un-happen the doses given.
        var order = Verified(requestedQuantity: 20m);
        order.RecordDispensed(5m, DateTimeOffset.UtcNow);

        order.Cancel(DateTimeOffset.UtcNow);

        // The status says cancelled -- nothing more may be dispensed -- and the five that were
        // given are still counted here and still on their dispense records (HIS-082).
        Assert.Equal(PharmacyOrderStatus.Cancelled, order.Status);
        Assert.Equal(5m, order.DispensedQuantity);
        Assert.False(order.AllowsDispensing);
    }

    [Fact]
    public void Cancel_BeforeAnyDispense_CancelsTheOrder()
    {
        var order = Create();

        order.Cancel(DateTimeOffset.UtcNow);

        Assert.Equal(PharmacyOrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void MarkPrepared_FromReceived_Throws()
    {
        var order = Create();

        Assert.Throws<InvalidOperationException>(() => order.MarkPrepared(DateTimeOffset.UtcNow));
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
                order.MarkUnderReview(DateTimeOffset.UtcNow);
                break;
            case PharmacyOrderStatus.WaitingForClarification:
                order.MarkAwaitingClarification(DateTimeOffset.UtcNow);
                break;
            case PharmacyOrderStatus.ReadyForPreparation:
                order.MarkReadyForPreparation(DateTimeOffset.UtcNow);
                break;
            case PharmacyOrderStatus.Prepared:
                order.MarkReadyForPreparation(DateTimeOffset.UtcNow);
                order.MarkPrepared(DateTimeOffset.UtcNow);
                break;
            case PharmacyOrderStatus.PartiallyDispensed:
                order.MarkReadyForPreparation(DateTimeOffset.UtcNow);
                order.RecordDispensed(1m, DateTimeOffset.UtcNow);
                break;
        }

        Assert.Equal(expected, order.AllowsDispensing);
    }
    [Fact]
    public void StatusChangedAt_StartsAtArrival_MovesWithEveryStatusChange_AndStaysPutOnANoOp()
    {
        var arrived = new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
        var order = PharmacyOrder.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Amoxicillin 500 mg",
            MedicationRoute.Oral, new DateOnly(2026, 6, 1), arrived, requestedQuantity: 10m);
        Assert.Equal(arrived, order.StatusChangedAt);

        order.MarkUnderReview(arrived.AddMinutes(5));
        Assert.Equal(arrived.AddMinutes(5), order.StatusChangedAt);

        // Same status again: the stage clock is not reset by a repeated call.
        order.MarkUnderReview(arrived.AddMinutes(9));
        Assert.Equal(arrived.AddMinutes(5), order.StatusChangedAt);

        // A priority re-grade or a routing change is not a status change.
        order.SetPriority(OrderPriority.Stat);
        order.AssignToLocation(Guid.NewGuid());
        Assert.Equal(arrived.AddMinutes(5), order.StatusChangedAt);

        order.MarkReadyForPreparation(arrived.AddMinutes(20));
        order.RecordDispensed(10m, arrived.AddMinutes(45));
        Assert.Equal(PharmacyOrderStatus.Dispensed, order.Status);
        Assert.Equal(arrived.AddMinutes(45), order.StatusChangedAt);

        order.ReverseDispensed(10m, arrived.AddMinutes(50));
        Assert.Equal(PharmacyOrderStatus.ReadyForPreparation, order.Status);
        Assert.Equal(arrived.AddMinutes(50), order.StatusChangedAt);
    }
}
