using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

/// <summary>
/// Spec §34's negative-stock rule, and the §23 count features that make §43's Stock Count scenario
/// (blind count → variance → recount → adjustment) possible to run at all.
/// </summary>
public class StockCountAndGuardTests
{
    // ---- §34: stock cannot go negative -------------------------------------------------------

    private static StockBalance NewBalance(decimal quantity) =>
        StockBalance.Create(Guid.NewGuid(), Guid.NewGuid(), null, null, StockStatus.Available, quantity);

    [Fact]
    public void Adjust_AppliesAnOrdinaryMovement()
    {
        var balance = NewBalance(100m);

        balance.Adjust(-40m);

        Assert.Equal(60m, balance.QuantityOnHand);
    }

    [Fact]
    public void Adjust_RefusesToTakeStockBelowZero()
    {
        // Twelve handlers check availability first, so this never fires in practice -- which is why
        // it is worth having. One new caller that forgets would breach the invariant silently.
        var balance = NewBalance(10m);

        Assert.Throws<InvalidOperationException>(() => balance.Adjust(-11m));
        Assert.Equal(10m, balance.QuantityOnHand);
    }

    [Fact]
    public void Adjust_AllowsAMovementDownToExactlyZero()
    {
        var balance = NewBalance(10m);

        balance.Adjust(-10m);

        Assert.Equal(0m, balance.QuantityOnHand);
    }

    [Fact]
    public void SetQuantity_IsNotSubjectToTheMovementGuard()
    {
        // The ledger rebuild restates the projection from the authoritative transactions; it is not
        // a movement, and making it fail on a negative would leave the projection unrepairable.
        var balance = NewBalance(10m);

        balance.SetQuantity(-5m);

        Assert.Equal(-5m, balance.QuantityOnHand);
    }

    // ---- §23.1/§23.2: count type, blind count, recount ------------------------------------------

    private static CycleCount NewCount() =>
        CycleCount.Create(_ => "CC-001", Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));

    [Fact]
    public void ACount_DefaultsToAVisibleCycleCount()
    {
        // Every count that existed before this change was a recurring cycle count with visible
        // expected quantities, and must keep reading that way.
        var count = NewCount();

        Assert.Equal(StockCountType.CycleCount, count.CountType);
        Assert.False(count.IsBlind);
    }

    [Fact]
    public void ACount_CanBeConfiguredAsABlindFullInventory()
    {
        var count = NewCount();

        count.Configure(StockCountType.FullInventoryCount, isBlind: true);

        Assert.Equal(StockCountType.FullInventoryCount, count.CountType);
        Assert.True(count.IsBlind);
    }

    [Fact]
    public void ACountThatHasStarted_CannotBeReconfigured()
    {
        // Turning a count blind halfway through would mean half its lines were counted against a
        // visible baseline, which is not a blind count.
        var count = NewCount();
        count.AddLine(Guid.NewGuid(), 100m);
        count.Start(resnapshotExpectedQuantities: false);

        Assert.Throws<InvalidOperationException>(() => count.Configure(StockCountType.SpotCount, true));
    }

    [Fact]
    public void ALine_CapturesLocationBatchAndStatus()
    {
        var count = NewCount();
        var locationId = Guid.NewGuid();
        var lotId = Guid.NewGuid();

        count.AddLine(Guid.NewGuid(), 50m, locationId, lotId, null, StockStatus.Quarantine);

        var line = count.Lines.Single();
        Assert.Equal(locationId, line.LocationId);
        Assert.Equal(lotId, line.StockLotId);
        Assert.Equal(StockStatus.Quarantine, line.StockStatus);
    }

    [Fact]
    public void ALine_DefaultsToAvailableStock()
    {
        var count = NewCount();
        count.AddLine(Guid.NewGuid(), 50m);

        Assert.Equal(StockStatus.Available, count.Lines.Single().StockStatus);
    }

    // ---- Recount ---------------------------------------------------------------------------------

    private static CycleCount StartedCountWithLine(decimal expected, decimal firstCount)
    {
        var count = NewCount();
        count.AddLine(Guid.NewGuid(), expected);
        count.Start(resnapshotExpectedQuantities: false);
        count.RecordCount(count.Lines.Single().Id, firstCount);
        return count;
    }

    [Fact]
    public void ARecount_KeepsTheFirstCountBesideTheSecond()
    {
        // The pair of counts is the evidence: agreement confirms a real variance, disagreement says
        // the first count was the problem.
        var count = StartedCountWithLine(expected: 100m, firstCount: 80m);
        var line = count.Lines.Single();

        count.Recount(line.Id, 100m, "Variance of 20 on a high-value item.");

        Assert.Equal(80m, line.FirstCountedQuantity);
        Assert.Equal(100m, line.CountedQuantity);
        Assert.Equal(0m, line.Variance);
        Assert.True(line.WasRecounted);
        Assert.Equal("Variance of 20 on a high-value item.", line.RecountReason);
    }

    [Fact]
    public void AThirdCount_StillPreservesTheOriginalFirstCount()
    {
        var count = StartedCountWithLine(expected: 100m, firstCount: 80m);
        var line = count.Lines.Single();

        count.Recount(line.Id, 90m, "Second look.");
        count.Recount(line.Id, 100m, "Third look with a supervisor.");

        Assert.Equal(80m, line.FirstCountedQuantity);
        Assert.Equal(100m, line.CountedQuantity);
    }

    [Fact]
    public void ARecount_RequiresAReason()
    {
        var count = StartedCountWithLine(expected: 100m, firstCount: 80m);

        Assert.Throws<ArgumentException>(() => count.Recount(count.Lines.Single().Id, 100m, "  "));
    }

    [Fact]
    public void ALineNeverCounted_CannotBeRecounted()
    {
        var count = NewCount();
        count.AddLine(Guid.NewGuid(), 100m);
        count.Start(resnapshotExpectedQuantities: false);

        Assert.Throws<InvalidOperationException>(
            () => count.Recount(count.Lines.Single().Id, 100m, "Second look."));
    }

    [Fact]
    public void ACountNotInProgress_CannotBeRecounted()
    {
        var count = NewCount();
        count.AddLine(Guid.NewGuid(), 100m);

        Assert.Throws<InvalidOperationException>(
            () => count.Recount(count.Lines.Single().Id, 100m, "Second look."));
    }
}
