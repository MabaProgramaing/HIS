using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

/// <summary>
/// The costing rules from spec §25.2. The one that matters most is the last group: a purchase today
/// must not change what a movement was worth yesterday. The stock valuation report used to violate
/// exactly that by valuing everything at the latest receipt price, which is what §34 forbids when it
/// says costing "must not depend on mutable current values without versioning".
/// </summary>
public class ItemCostStateTests
{
    private static ItemCostState NewState() =>
        ItemCostState.Create(Guid.NewGuid(), Guid.NewGuid(), "JOD");

    [Fact]
    public void CostPostedEvent_CarriesTheTransactionTypeAndReasonThatCausedIt()
    {
        var state = NewState();
        state.ReceiveAt(10m, 2m, InventoryTransactionType.Receipt);
        state.IssueAt(4m, InventoryTransactionType.DisposalOut, "EXPIRED");
        state.AbsorbAt(1m, 2m, InventoryTransactionType.PositiveAdjustment);

        var events = state.DomainEvents
            .OfType<GreenLand.Domain.Events.Inventory.InventoryCostPostedDomainEvent>().ToList();

        Assert.Equal(3, events.Count);
        Assert.Equal(InventoryTransactionType.Receipt, events[0].TransactionType);
        Assert.Equal(InventoryTransactionType.DisposalOut, events[1].TransactionType);
        Assert.Equal("EXPIRED", events[1].ReasonCode);
        Assert.Equal(InventoryTransactionType.PositiveAdjustment, events[2].TransactionType);
    }

    [Fact]
    public void CostPostedEvent_TypeIsOptional_ForCallersThatDoNotKnowIt()
    {
        var state = NewState();
        state.ReceiveAt(10m, 2m);

        var posted = Assert.Single(state.DomainEvents
            .OfType<GreenLand.Domain.Events.Inventory.InventoryCostPostedDomainEvent>());

        Assert.Null(posted.TransactionType);
        Assert.Null(posted.ReasonCode);
    }

    [Fact]
    public void Create_StartsEmptyRatherThanAtZeroCost()
    {
        var state = NewState();

        Assert.Equal(0m, state.QuantityOnHand);
        Assert.Equal(0m, state.AverageUnitCost);
        Assert.Equal(0m, state.TotalValue);
    }

    [Fact]
    public void Create_NormalisesTheCurrencyCode()
    {
        var state = ItemCostState.Create(Guid.NewGuid(), Guid.NewGuid(), " jod ");

        Assert.Equal("JOD", state.CurrencyCode);
    }

    [Fact]
    public void FirstReceipt_TakesThePricePaid()
    {
        var state = NewState();

        var average = state.ReceiveAt(100m, 2.50m);

        Assert.Equal(2.50m, average);
        Assert.Equal(100m, state.QuantityOnHand);
        Assert.Equal(250m, state.TotalValue);
    }

    [Fact]
    public void SecondReceiptAtANewPrice_MovesTheAverageBetweenTheTwoPrices()
    {
        var state = NewState();
        state.ReceiveAt(100m, 2m);

        // 100 @ 2 plus 100 @ 4 is 600 over 200 units.
        var average = state.ReceiveAt(100m, 4m);

        Assert.Equal(3m, average);
        Assert.Equal(200m, state.QuantityOnHand);
        Assert.Equal(600m, state.TotalValue);
    }

    [Fact]
    public void SecondReceipt_WeightsByQuantityRatherThanAveragingThePrices()
    {
        var state = NewState();
        state.ReceiveAt(900m, 1m);

        // A tiny purchase at a high price must barely move the average; a plain mean of 1 and 11
        // would say 6, which would overstate the stock roughly six-fold.
        var average = state.ReceiveAt(100m, 11m);

        Assert.Equal(2m, average);
    }

    // ---- The §34 rule: history does not get revalued ------------------------------------------

    [Fact]
    public void AReceiptAtANewPrice_DoesNotChangeWhatEarlierMovementsWereWorth()
    {
        var itemId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var state = ItemCostState.Create(itemId, warehouseId, "JOD");
        state.ReceiveAt(100m, 2m);

        var earlierIssue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, itemId, warehouseId, 10m);
        earlierIssue.ApplyCost(state.IssueAt(10m), CostMethod.WeightedAverage);

        // The hospital now buys the same item at double the price.
        state.ReceiveAt(100m, 4m);

        Assert.Equal(2m, earlierIssue.UnitCost);
        Assert.Equal(20m, earlierIssue.TotalCost);
    }

    [Fact]
    public void AnIssue_IsValuedAtTheAverageInForceAndLeavesItUnchanged()
    {
        var state = NewState();
        state.ReceiveAt(100m, 2m);
        state.ReceiveAt(100m, 4m);

        var unitCost = state.IssueAt(50m);

        Assert.Equal(3m, unitCost);
        Assert.Equal(3m, state.AverageUnitCost);
        Assert.Equal(150m, state.QuantityOnHand);
        Assert.Equal(450m, state.TotalValue);
    }

    [Fact]
    public void AnInternalTransfer_PreservesCostAndCreatesNoNewPurchaseCost()
    {
        var itemId = Guid.NewGuid();
        var source = ItemCostState.Create(itemId, Guid.NewGuid(), "JOD");
        var destination = ItemCostState.Create(itemId, Guid.NewGuid(), "JOD");
        source.ReceiveAt(100m, 5m);

        var movedCost = source.IssueAt(40m);
        destination.AbsorbAt(40m, movedCost);

        // The value left one warehouse and arrived in the other; nothing was created or destroyed.
        Assert.Equal(5m, destination.AverageUnitCost);
        Assert.Equal(200m, destination.TotalValue);
        Assert.Equal(300m, source.TotalValue);
        Assert.Equal(500m, source.TotalValue + destination.TotalValue);
    }

    [Fact]
    public void AbsorbingIntoAWarehouseThatAlreadyHasStock_BlendsTheTwoCosts()
    {
        var destination = NewState();
        destination.ReceiveAt(100m, 1m);

        destination.AbsorbAt(100m, 3m);

        Assert.Equal(2m, destination.AverageUnitCost);
    }

    // ---- Guards --------------------------------------------------------------------------------

    [Fact]
    public void ReceiveAt_RejectsANonPositiveQuantity()
    {
        var state = NewState();

        Assert.Throws<ArgumentOutOfRangeException>(() => state.ReceiveAt(0m, 5m));
    }

    [Fact]
    public void ReceiveAt_RejectsANegativePrice()
    {
        var state = NewState();

        Assert.Throws<ArgumentOutOfRangeException>(() => state.ReceiveAt(10m, -1m));
    }

    [Fact]
    public void IssueAt_RejectsANonPositiveQuantity()
    {
        var state = NewState();

        Assert.Throws<ArgumentOutOfRangeException>(() => state.IssueAt(0m));
    }

    [Fact]
    public void TotalValue_NeverGoesNegativeWhenMoreIsIssuedThanWasCosted()
    {
        // Availability is enforced elsewhere, but a costing state that could go negative would show
        // up as a negative stock value in the valuation report, which is worse than being merely wrong.
        var state = NewState();
        state.ReceiveAt(10m, 2m);

        state.IssueAt(50m);

        Assert.Equal(0m, state.TotalValue);
    }

    [Fact]
    public void EachCostingMovement_RaisesTheFinanceEvent()
    {
        var state = NewState();

        state.ReceiveAt(10m, 2m);
        state.IssueAt(4m);

        Assert.Equal(2, state.DomainEvents.Count);
    }
}
