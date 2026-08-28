using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

public class PharmacyReturnTests
{
    private static PharmacyReturn Create(Guid? witnessId = null, Guid? receivedBy = null) =>
        PharmacyReturn.Create(
            "PHRET-2026-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), receivedBy ?? Guid.NewGuid(), DateTimeOffset.UtcNow, witnessId);

    [Fact]
    public void Create_StartsAsADraft()
    {
        Assert.Equal(PharmacyReturnStatus.Draft, Create().Status);
    }

    [Fact]
    public void Create_WithoutADispense_Throws()
    {
        // A return always references what was given out; it never invents its own product.
        Assert.Throws<ArgumentException>(() => PharmacyReturn.Create(
            "PHRET-1", Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WitnessIsTheReceivingPharmacist_Throws()
    {
        var pharmacist = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => Create(witnessId: pharmacist, receivedBy: pharmacist));
    }

    [Fact]
    public void CompleteStockCommit_WithoutBeginning_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Create().CompleteStockCommit(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void CompleteStockCommit_AfterBeginning_Completes()
    {
        var pharmacyReturn = Create();
        pharmacyReturn.BeginStockCommit();

        pharmacyReturn.CompleteStockCommit(DateTimeOffset.UtcNow);

        Assert.Equal(PharmacyReturnStatus.Completed, pharmacyReturn.Status);
        Assert.NotNull(pharmacyReturn.CompletedAt);
    }

    [Fact]
    public void FailStockCommit_ThenRetry_ClearsTheError()
    {
        var pharmacyReturn = Create();
        pharmacyReturn.BeginStockCommit();
        pharmacyReturn.FailStockCommit("Inventory timed out");

        pharmacyReturn.BeginStockCommit();
        pharmacyReturn.CompleteStockCommit(DateTimeOffset.UtcNow);

        Assert.Equal(PharmacyReturnStatus.Completed, pharmacyReturn.Status);
        Assert.Null(pharmacyReturn.StockCommitError);
    }

    [Fact]
    public void RaiseWasted_CarriesTheWitness()
    {
        // The witness is the part a controlled-drug register has to be able to prove.
        var witness = Guid.NewGuid();
        var pharmacyReturn = Create(witnessId: witness);

        pharmacyReturn.RaiseWasted(Guid.NewGuid(), Guid.NewGuid(), 5m, isControlled: true);

        var wasted = Assert.IsType<MedicationWastedDomainEvent>(Assert.Single(pharmacyReturn.DomainEvents));
        Assert.Equal(witness, wasted.WitnessUserId);
        Assert.True(wasted.IsControlled);
    }

    [Fact]
    public void RaiseReturned_CarriesWhetherItWentBackOnTheShelf()
    {
        var pharmacyReturn = Create();

        pharmacyReturn.RaiseReturned(Guid.NewGuid(), Guid.NewGuid(), 5m, restocked: false);

        var returned = Assert.IsType<MedicationReturnedDomainEvent>(Assert.Single(pharmacyReturn.DomainEvents));
        Assert.False(returned.Restocked);
    }
}

public class PharmacyReturnLineTests
{
    private static PharmacyReturnLine Create(
        ReturnDisposition disposition = ReturnDisposition.Restock, Guid? reasonId = null, decimal quantity = 5m) =>
        PharmacyReturnLine.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            quantity, disposition, dispositionReasonItemId: reasonId);

    [Fact]
    public void Create_WasteWithoutAReason_Throws()
    {
        // Otherwise the waste report and the controlled register both have a hole in them.
        Assert.Throws<ArgumentException>(() => Create(ReturnDisposition.Waste));
    }

    [Fact]
    public void Create_WasteWithAReason_Succeeds()
    {
        var line = Create(ReturnDisposition.Waste, reasonId: Guid.NewGuid());

        Assert.Equal(ReturnDisposition.Waste, line.Disposition);
        Assert.False(line.ReturnsToAvailableStock);
    }

    [Fact]
    public void Create_RestockNeedsNoReason()
    {
        Assert.True(Create().ReturnsToAvailableStock);
    }

    [Fact]
    public void Create_QuarantineDoesNotReturnToAvailableStock()
    {
        Assert.False(Create(ReturnDisposition.Quarantine, reasonId: Guid.NewGuid()).ReturnsToAvailableStock);
    }

    [Fact]
    public void Create_QuarantineWithoutAReason_Throws()
    {
        // Holding a medication without saying why is as opaque as destroying it without saying why.
        Assert.Throws<ArgumentException>(() => Create(ReturnDisposition.Quarantine));
    }

    [Fact]
    public void Create_WithNonPositiveQuantity_Throws()
    {
        Assert.Throws<ArgumentException>(() => Create(quantity: 0m));
    }

    [Fact]
    public void Create_DerivesAStableStockSourceKey()
    {
        var line = Create();

        Assert.Equal($"PHARM-RL-{line.Id:N}", line.StockSourceKey);
    }

    [Fact]
    public void AttachInventoryTransaction_WithADifferentTransaction_Throws()
    {
        var line = Create();
        line.AttachInventoryTransaction(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => line.AttachInventoryTransaction(Guid.NewGuid()));
    }
}

public class DispenseDeliveryTests
{
    private static Dispense Finalized()
    {
        var dispense = Dispense.Create(
            "DISP-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        dispense.BeginStockCommit();
        dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: true);
        dispense.ClearDomainEvents();

        return dispense;
    }

    [Fact]
    public void MarkDelivered_OnADraft_Throws()
    {
        var dispense = Dispense.Create(
            "DISP-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => dispense.MarkDelivered(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void MarkDelivered_RecordsTheReceiverAndRaisesTheHandOff()
    {
        var dispense = Finalized();
        var receiver = Guid.NewGuid();

        dispense.MarkDelivered(receiver, DateTimeOffset.UtcNow, " handed to ward ");

        Assert.Equal(receiver, dispense.ReceivedByUserId);
        Assert.NotNull(dispense.DeliveredAt);
        Assert.Equal("handed to ward", dispense.DeliveryNotes);
        Assert.IsType<DispenseDeliveredDomainEvent>(Assert.Single(dispense.DomainEvents));
    }

    [Fact]
    public void CompleteStockCommit_RaisesTheFinalizedEvent()
    {
        var dispense = Dispense.Create(
            "DISP-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        dispense.BeginStockCommit();

        dispense.CompleteStockCommit(DateTimeOffset.UtcNow, isComplete: false);

        var finalized = Assert.IsType<DispenseFinalizedDomainEvent>(Assert.Single(dispense.DomainEvents));
        Assert.False(finalized.IsComplete);
    }

    [Fact]
    public void RaiseLineCharged_CarriesTheChargeableFacts()
    {
        var dispense = Finalized();
        var lineId = Guid.NewGuid();

        dispense.RaiseLineCharged(lineId, Guid.NewGuid(), "AMOX-500", Guid.NewGuid(), Guid.NewGuid(), 20m, Guid.NewGuid());

        var charged = Assert.IsType<DispenseLineChargedDomainEvent>(Assert.Single(dispense.DomainEvents));
        Assert.Equal(lineId, charged.DispenseLineId);
        Assert.Equal("AMOX-500", charged.MedicationCode);
        Assert.Equal(20m, charged.Quantity);
    }
}
