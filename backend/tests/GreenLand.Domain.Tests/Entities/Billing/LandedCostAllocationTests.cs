using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Billing;

/// <summary>Spec §131-132: sharing a shipment's additional charges across its received lines, and
/// the classification that decides whether a charge becomes stock value at all.</summary>
public class LandedCostAllocationTests
{
    private static readonly DateOnly AllocationDate = new(2026, 3, 10);

    private static LandedCostAllocation NewAllocation() => LandedCostAllocation.Create(_ => "LC-0001", AllocationDate);

    private static LandedCostReceiptLine AddLine(
        LandedCostAllocation allocation, decimal quantity, decimal unitCost,
        decimal? weight = null, decimal? volume = null, decimal? custom = null) =>
        allocation.AddReceiptLine(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), quantity, unitCost, weight, volume, custom);

    private static LandedCostCharge AddCharge(
        LandedCostAllocation allocation, decimal amount, LandedCostAllocationBasis basis,
        LandedCostTreatment treatment = LandedCostTreatment.InventoryCost) =>
        allocation.AddCharge(LandedCostChargeType.Shipping, treatment, basis, LandedCostPayee.GoodsSupplier, amount);

    private static decimal ShareOf(IReadOnlyList<LandedCostShare> shares, LandedCostCharge charge, LandedCostReceiptLine line) =>
        shares.Single(s => s.ChargeId == charge.Id && s.ReceiptLineId == line.Id).Amount;

    // --- Each allocation basis ---

    [Fact]
    public void ByQuantity_SharesInProportionToUnitsReceived()
    {
        var allocation = NewAllocation();
        var a = AddLine(allocation, 10m, 5m);
        var b = AddLine(allocation, 30m, 1m);
        var charge = AddCharge(allocation, 100m, LandedCostAllocationBasis.Quantity);

        var shares = allocation.ComputeShares();

        Assert.Equal(25m, ShareOf(shares, charge, a));
        Assert.Equal(75m, ShareOf(shares, charge, b));
    }

    [Fact]
    public void ByValue_SharesInProportionToSupplierValue_NotUnits()
    {
        var allocation = NewAllocation();
        // Equal units, but the second is worth three times as much.
        var a = AddLine(allocation, 10m, 5m);
        var b = AddLine(allocation, 10m, 15m);
        var charge = AddCharge(allocation, 100m, LandedCostAllocationBasis.Value);

        var shares = allocation.ComputeShares();

        Assert.Equal(25m, ShareOf(shares, charge, a));
        Assert.Equal(75m, ShareOf(shares, charge, b));
    }

    [Fact]
    public void ByWeight_SharesInProportionToShippedWeight()
    {
        var allocation = NewAllocation();
        var heavy = AddLine(allocation, 1m, 100m, weight: 80m);
        var light = AddLine(allocation, 100m, 1m, weight: 20m);
        var charge = AddCharge(allocation, 50m, LandedCostAllocationBasis.Weight);

        var shares = allocation.ComputeShares();

        Assert.Equal(40m, ShareOf(shares, charge, heavy));
        Assert.Equal(10m, ShareOf(shares, charge, light));
    }

    [Fact]
    public void ByVolume_SharesInProportionToShippedVolume()
    {
        var allocation = NewAllocation();
        var bulky = AddLine(allocation, 1m, 1m, volume: 3m);
        var compact = AddLine(allocation, 1m, 1m, volume: 1m);
        var charge = AddCharge(allocation, 200m, LandedCostAllocationBasis.Volume);

        var shares = allocation.ComputeShares();

        Assert.Equal(150m, ShareOf(shares, charge, bulky));
        Assert.Equal(50m, ShareOf(shares, charge, compact));
    }

    [Fact]
    public void ByCustomFactor_SharesInProportionToTheStatedFactors()
    {
        var allocation = NewAllocation();
        var a = AddLine(allocation, 5m, 5m, custom: 1m);
        var b = AddLine(allocation, 5m, 5m, custom: 4m);
        var c = AddLine(allocation, 5m, 5m, custom: 0m);
        var charge = AddCharge(allocation, 10m, LandedCostAllocationBasis.Custom);

        var shares = allocation.ComputeShares();

        Assert.Equal(2m, ShareOf(shares, charge, a));
        Assert.Equal(8m, ShareOf(shares, charge, b));
        Assert.Equal(0m, ShareOf(shares, charge, c));
    }

    // --- Rounding ---

    [Fact]
    public void AThreeWaySplit_RoundsSoTheSharesAddBackToTheChargeExactly()
    {
        var allocation = NewAllocation();
        var a = AddLine(allocation, 1m, 1m);
        var b = AddLine(allocation, 1m, 1m);
        var c = AddLine(allocation, 1m, 1m);
        var charge = AddCharge(allocation, 100m, LandedCostAllocationBasis.Quantity);

        var shares = allocation.ComputeShares();

        Assert.Equal(100m, shares.Sum(s => s.Amount));
        // The remainder lands once, on the first of the tied largest lines.
        Assert.Equal(33.3334m, ShareOf(shares, charge, a));
        Assert.Equal(33.3333m, ShareOf(shares, charge, b));
        Assert.Equal(33.3333m, ShareOf(shares, charge, c));
    }

    [Fact]
    public void ConfiguredRounding_SetsEachShareToItsOwnPrecision_AndStillAddsBackExactly()
    {
        var allocation = NewAllocation();
        var a = AddLine(allocation, 1m, 1m);
        var b = AddLine(allocation, 1m, 1m);
        var c = AddLine(allocation, 1m, 1m);
        var charge = AddCharge(allocation, 100m, LandedCostAllocationBasis.Quantity);

        var shares = allocation.ComputeShares(new RoundingRule(2, RoundingMethod.HalfAwayFromZero));

        Assert.Equal(100m, shares.Sum(s => s.Amount));
        Assert.Equal(33.34m, ShareOf(shares, charge, a));
        Assert.Equal(33.33m, ShareOf(shares, charge, b));
        Assert.Equal(33.33m, ShareOf(shares, charge, c));
    }

    [Fact]
    public void SeveralChargesOnDifferentBases_OverSeveralLines_EachAddBackToItsOwnCharge()
    {
        var allocation = NewAllocation();
        var lines = new[]
        {
            AddLine(allocation, 7m, 3.1234m, weight: 12.5m, volume: 0.33m, custom: 3m),
            AddLine(allocation, 13m, 0.9999m, weight: 7.25m, volume: 0.71m, custom: 1m),
            AddLine(allocation, 1m, 250m, weight: 0.4m, volume: 0.02m, custom: 7m),
            AddLine(allocation, 29m, 11.07m, weight: 101m, volume: 1.13m, custom: 2m),
        };

        var freight = allocation.AddCharge(
            LandedCostChargeType.Shipping, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Weight,
            LandedCostPayee.GoodsSupplier, 1234.5677m);
        var duty = allocation.AddCharge(
            LandedCostChargeType.Customs, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Value,
            LandedCostPayee.ThirdParty, 777.7777m, supplierId: Guid.NewGuid());
        var insurance = allocation.AddCharge(
            LandedCostChargeType.Insurance, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Volume,
            LandedCostPayee.ThirdParty, 99.99m, supplierId: Guid.NewGuid());
        var handling = allocation.AddCharge(
            LandedCostChargeType.HandlingFee, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Quantity,
            LandedCostPayee.GoodsSupplier, 10.01m);
        var split = allocation.AddCharge(
            LandedCostChargeType.ServiceFee, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Custom,
            LandedCostPayee.GoodsSupplier, 1m);
        var brokerFee = allocation.AddCharge(
            LandedCostChargeType.ServiceFee, LandedCostTreatment.Expense, LandedCostAllocationBasis.Quantity,
            LandedCostPayee.ThirdParty, 45m, supplierId: Guid.NewGuid());

        var shares = allocation.ComputeShares();

        foreach (var charge in new[] { freight, duty, insurance, handling, split })
            Assert.Equal(charge.CostAmount, shares.Where(s => s.ChargeId == charge.Id).Sum(s => s.Amount));

        Assert.DoesNotContain(shares, s => s.ChargeId == brokerFee.Id);

        var byLine = allocation.AllocatedByLine();
        Assert.Equal(allocation.InventoryCostTotal, byLine.Values.Sum());
        Assert.Equal(lines.Length, byLine.Count);
        Assert.Equal(45m, allocation.ExpenseTotal);
    }

    // --- Classification and tax (spec §132) ---

    [Fact]
    public void AnExpenseCharge_IsNotAllocated()
    {
        var allocation = NewAllocation();
        var line = AddLine(allocation, 10m, 1m);
        AddCharge(allocation, 30m, LandedCostAllocationBasis.Quantity, LandedCostTreatment.Expense);

        Assert.Empty(allocation.ComputeShares());
        Assert.Equal(0m, allocation.AllocatedByLine()[line.Id]);
        Assert.Equal(30m, allocation.ExpenseTotal);
        Assert.Equal(0m, allocation.InventoryCostTotal);
    }

    [Fact]
    public void RecoverableTax_IsNotACostOfTheGoods_ButUnrecoverableTaxIs()
    {
        var allocation = NewAllocation();
        var line = AddLine(allocation, 10m, 1m);
        var taxCode = Guid.NewGuid();

        var recoverable = allocation.AddCharge(
            LandedCostChargeType.Shipping, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Quantity,
            LandedCostPayee.GoodsSupplier, 100m, taxCodeId: taxCode, taxRate: 16m, isTaxRecoverable: true);
        var unrecoverable = allocation.AddCharge(
            LandedCostChargeType.Insurance, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Quantity,
            LandedCostPayee.GoodsSupplier, 100m, taxCodeId: taxCode, taxRate: 16m, isTaxRecoverable: false);

        Assert.True(recoverable.IsTaxable);
        Assert.Equal(16m, recoverable.TaxAmount);
        Assert.Equal(100m, recoverable.CostAmount);
        Assert.Equal(116m, unrecoverable.CostAmount);
        Assert.Equal(216m, allocation.AllocatedByLine()[line.Id]);
        Assert.Equal(32m, allocation.TaxTotal);
    }

    [Fact]
    public void AnUntaxedCharge_CountsAsRecoverable_SoItsCostIsItsAmount()
    {
        var allocation = NewAllocation();
        var charge = allocation.AddCharge(
            LandedCostChargeType.Shipping, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Quantity,
            LandedCostPayee.GoodsSupplier, 50m, isTaxRecoverable: false);

        Assert.False(charge.IsTaxable);
        Assert.Equal(50m, charge.CostAmount);
    }

    [Fact]
    public void AThirdPartyCharge_MustNameItsSupplier()
    {
        var allocation = NewAllocation();

        Assert.Throws<ArgumentException>(() => allocation.AddCharge(
            LandedCostChargeType.Customs, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Value,
            LandedCostPayee.ThirdParty, 10m));
    }

    [Fact]
    public void AnInventoryCostCharge_TakesNoExpenseAccount()
    {
        var allocation = NewAllocation();

        Assert.Throws<ArgumentException>(() => allocation.AddCharge(
            LandedCostChargeType.Shipping, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Quantity,
            LandedCostPayee.GoodsSupplier, 10m, expenseAccountId: Guid.NewGuid()));
    }

    // --- What cannot be allocated ---

    [Fact]
    public void ABasisSomeLineDidNotState_CannotBeAllocated()
    {
        var allocation = NewAllocation();
        AddLine(allocation, 1m, 1m, weight: 5m);
        AddLine(allocation, 1m, 1m);
        AddCharge(allocation, 10m, LandedCostAllocationBasis.Weight);

        Assert.Throws<InvalidOperationException>(() => allocation.ComputeShares());
    }

    [Fact]
    public void ABasisThatAddsUpToZero_CannotBeAllocated()
    {
        var allocation = NewAllocation();
        AddLine(allocation, 1m, 1m, volume: 0m);
        AddCharge(allocation, 10m, LandedCostAllocationBasis.Volume);

        Assert.Throws<InvalidOperationException>(() => allocation.ComputeShares());
    }

    [Fact]
    public void TheSameReceiptLine_CannotBeAddedTwice()
    {
        var allocation = NewAllocation();
        var receiptLineId = Guid.NewGuid();
        allocation.AddReceiptLine(Guid.NewGuid(), receiptLineId, Guid.NewGuid(), Guid.NewGuid(), 1m, 1m);

        Assert.Throws<ArgumentException>(() =>
            allocation.AddReceiptLine(Guid.NewGuid(), receiptLineId, Guid.NewGuid(), Guid.NewGuid(), 1m, 1m));
    }

    // --- Lifecycle ---

    [Fact]
    public void Post_RecordsEachLinesCapitalisedAndConsumedParts_AndFreezesTheAllocation()
    {
        var allocation = NewAllocation();
        var a = AddLine(allocation, 10m, 1m);
        var b = AddLine(allocation, 10m, 1m);
        AddCharge(allocation, 20m, LandedCostAllocationBasis.Quantity);

        allocation.Post(Guid.NewGuid(), DateTimeOffset.UtcNow, new Dictionary<Guid, decimal> { [a.Id] = 10m, [b.Id] = 4m });

        Assert.Equal(LandedCostAllocationStatus.Posted, allocation.Status);
        Assert.Equal(10m, a.AllocatedAmount);
        Assert.Equal(0m, a.ConsumedAmount);
        Assert.Equal(4m, b.CapitalizedAmount);
        Assert.Equal(6m, b.ConsumedAmount);
        Assert.Throws<InvalidOperationException>(() => AddCharge(allocation, 1m, LandedCostAllocationBasis.Quantity));
        Assert.Throws<InvalidOperationException>(() => allocation.Cancel());
    }

    [Fact]
    public void Post_WithoutCharges_IsRefused()
    {
        var allocation = NewAllocation();
        AddLine(allocation, 1m, 1m);

        Assert.Throws<InvalidOperationException>(() =>
            allocation.Post(Guid.NewGuid(), DateTimeOffset.UtcNow, new Dictionary<Guid, decimal>()));
    }

    [Fact]
    public void ACancelledDraft_CannotBePosted()
    {
        var allocation = NewAllocation();
        AddLine(allocation, 1m, 1m);
        AddCharge(allocation, 1m, LandedCostAllocationBasis.Quantity);
        allocation.Cancel();

        Assert.Throws<InvalidOperationException>(() =>
            allocation.Post(Guid.NewGuid(), DateTimeOffset.UtcNow, new Dictionary<Guid, decimal>()));
    }

    // --- The cost it lands on ---

    [Fact]
    public void ACostLayer_RaisedByLandedCost_PricesWhatIsLeftOfItAtTheLandedCost()
    {
        var layer = InventoryCostLayer.Create(Guid.NewGuid(), Guid.NewGuid(), 10m, 2m, DateTimeOffset.UtcNow, "JOD", Guid.NewGuid());

        layer.AddLandedCost(0.35m);

        Assert.Equal(2.35m, layer.UnitCost);
        Assert.Throws<ArgumentOutOfRangeException>(() => layer.AddLandedCost(-1m));
    }

    [Fact]
    public void Revalue_AddsValueWithoutQuantity_AndMovesTheAverage()
    {
        var state = ItemCostState.Create(Guid.NewGuid(), Guid.NewGuid(), "JOD");
        state.ReceiveAt(10m, 2m);

        state.Revalue(5m);

        Assert.Equal(10m, state.QuantityOnHand);
        Assert.Equal(25m, state.TotalValue);
        Assert.Equal(2.5m, state.AverageUnitCost);
    }
}
