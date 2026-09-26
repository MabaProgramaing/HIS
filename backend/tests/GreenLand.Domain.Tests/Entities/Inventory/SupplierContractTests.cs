using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

/// <summary>
/// The §27.3 controls: an expired contract is never treated as active, and a price change is
/// effective-dated rather than a retroactive overwrite.
/// </summary>
public class SupplierContractTests
{
    private static readonly DateOnly Jan = new(2026, 1, 1);
    private static readonly DateOnly Jun = new(2026, 6, 1);
    private static readonly DateOnly Dec = new(2026, 12, 31);

    private static SupplierContract NewContract(DateOnly? from = null, DateOnly? to = null) =>
        SupplierContract.Create("CT-001", Guid.NewGuid(), "JOD", from ?? Jan, to);

    private static SupplierContract ActiveContract(Guid itemId, decimal price, DateOnly? to = null)
    {
        var contract = NewContract(Jan, to);
        contract.AddLine(itemId, price, Jan);
        contract.Activate();
        return contract;
    }

    [Fact]
    public void Create_NormalisesTheCurrencyAndStartsAsADraft()
    {
        var contract = SupplierContract.Create("ct-001", Guid.NewGuid(), " jod ", Jan);

        Assert.Equal("JOD", contract.CurrencyCode);
        Assert.Equal(SupplierContractStatus.Draft, contract.Status);
    }

    [Fact]
    public void Create_RejectsAWindowThatEndsBeforeItStarts()
    {
        Assert.Throws<ArgumentException>(() =>
            SupplierContract.Create("CT-001", Guid.NewGuid(), "JOD", Dec, Jan));
    }

    [Fact]
    public void ADraft_PricesNothing()
    {
        var itemId = Guid.NewGuid();
        var contract = NewContract();
        contract.AddLine(itemId, 5m, Jan);

        Assert.Null(contract.PriceFor(itemId, 10m, Jun));
    }

    [Fact]
    public void AnEmptyContract_CannotBeActivated()
    {
        // Activating a contract that prices nothing would put a live agreement on record that can
        // never apply to anything.
        var contract = NewContract();

        Assert.Throws<InvalidOperationException>(contract.Activate);
    }

    [Fact]
    public void AnActiveContract_PricesItsItem()
    {
        var itemId = Guid.NewGuid();
        var contract = ActiveContract(itemId, 5m);

        Assert.Equal(5m, contract.PriceFor(itemId, 10m, Jun));
    }

    [Fact]
    public void AnItemTheContractDoesNotCover_IsNotPriced()
    {
        var contract = ActiveContract(Guid.NewGuid(), 5m);

        Assert.Null(contract.PriceFor(Guid.NewGuid(), 10m, Jun));
    }

    // ---- §27.3: expired contracts stay readable but are never active --------------------------

    [Fact]
    public void AContractWhoseWindowHasPassed_IsNotActive()
    {
        var itemId = Guid.NewGuid();
        var contract = ActiveContract(itemId, 5m, to: Jun);

        Assert.False(contract.IsActiveOn(Dec));
        Assert.Null(contract.PriceFor(itemId, 10m, Dec));
    }

    [Fact]
    public void AnExpiredContract_IsStillReadable()
    {
        // The status stays Active and the lines survive: §27.3 requires the record to remain
        // historically accessible so an order raised under it can still explain its price.
        var itemId = Guid.NewGuid();
        var contract = ActiveContract(itemId, 5m, to: Jun);

        Assert.Equal(SupplierContractStatus.Active, contract.Status);
        Assert.Single(contract.Lines);
        Assert.Equal(5m, contract.Lines.First().ContractPrice);
    }

    [Fact]
    public void AContractBeforeItsStartDate_IsNotYetActive()
    {
        var itemId = Guid.NewGuid();
        var contract = ActiveContract(itemId, 5m);

        Assert.False(contract.IsActiveOn(new DateOnly(2025, 12, 31)));
    }

    [Fact]
    public void ATerminatedContract_IsNeverActive()
    {
        var itemId = Guid.NewGuid();
        var contract = ActiveContract(itemId, 5m);

        contract.Terminate("Supplier failed two quality audits.");

        Assert.False(contract.IsActiveOn(Jun));
        Assert.Equal("Supplier failed two quality audits.", contract.TerminationReason);
    }

    [Fact]
    public void Terminating_RequiresAReason()
    {
        var contract = ActiveContract(Guid.NewGuid(), 5m);

        Assert.Throws<ArgumentException>(() => contract.Terminate("  "));
    }

    // ---- §27.3: effective-dated versioning, never a retroactive overwrite ----------------------

    [Fact]
    public void Repricing_ClosesTheOldPriceAndOpensASuccessor()
    {
        var itemId = Guid.NewGuid();
        var contract = ActiveContract(itemId, 5m);

        contract.Reprice(itemId, 6m, Jun);

        Assert.Equal(2, contract.Lines.Count);
        Assert.Equal(Jun.AddDays(-1), contract.Lines.First(l => l.ContractPrice == 5m).EffectiveTo);
    }

    [Fact]
    public void Repricing_LeavesTheOldPriceInForceForTheDatesItCovered()
    {
        // The point of versioning: a purchase order raised in March still explains itself at 5,
        // not at the price negotiated in June.
        var itemId = Guid.NewGuid();
        var contract = ActiveContract(itemId, 5m);

        contract.Reprice(itemId, 6m, Jun);

        Assert.Equal(5m, contract.PriceFor(itemId, 10m, new DateOnly(2026, 3, 1)));
        Assert.Equal(6m, contract.PriceFor(itemId, 10m, Jun));
    }

    [Fact]
    public void Repricing_RefusesToBackDateOverAnExistingPrice()
    {
        var itemId = Guid.NewGuid();
        var contract = ActiveContract(itemId, 5m);

        Assert.Throws<ArgumentException>(() => contract.Reprice(itemId, 6m, Jan));
    }

    [Fact]
    public void Repricing_AnItemTheContractDoesNotPrice_Fails()
    {
        var contract = ActiveContract(Guid.NewGuid(), 5m);

        Assert.Throws<InvalidOperationException>(() => contract.Reprice(Guid.NewGuid(), 6m, Jun));
    }

    [Fact]
    public void ATerminatedContract_CannotBeRepriced()
    {
        var itemId = Guid.NewGuid();
        var contract = ActiveContract(itemId, 5m);
        contract.Terminate("Ended by mutual agreement.");

        Assert.Throws<InvalidOperationException>(() => contract.Reprice(itemId, 6m, Jun));
    }

    // ---- §27.2: volume breaks -------------------------------------------------------------------

    [Fact]
    public void AVolumeBreak_AppliesAtOrAboveItsThreshold()
    {
        var itemId = Guid.NewGuid();
        var contract = NewContract();
        var line = contract.AddLine(itemId, 5m, Jan);
        line.AddVolumeBreak(100m, 4.5m);
        contract.Activate();

        Assert.Equal(5m, contract.PriceFor(itemId, 99m, Jun));
        Assert.Equal(4.5m, contract.PriceFor(itemId, 100m, Jun));
    }

    [Fact]
    public void TheBestQualifyingBreak_Wins()
    {
        var itemId = Guid.NewGuid();
        var contract = NewContract();
        var line = contract.AddLine(itemId, 5m, Jan);
        line.AddVolumeBreak(100m, 4.5m);
        line.AddVolumeBreak(500m, 4m);
        contract.Activate();

        // Thresholds, not bands: ordering above the highest one still earns that price.
        Assert.Equal(4m, contract.PriceFor(itemId, 1000m, Jun));
    }

    [Fact]
    public void ADuplicateVolumeBreakThreshold_IsRejected()
    {
        var contract = NewContract();
        var line = contract.AddLine(Guid.NewGuid(), 5m, Jan);
        line.AddVolumeBreak(100m, 4.5m);

        Assert.Throws<InvalidOperationException>(() => line.AddVolumeBreak(100m, 4m));
    }

    [Fact]
    public void ANegativeContractPrice_IsRejected()
    {
        var contract = NewContract();

        Assert.Throws<ArgumentOutOfRangeException>(() => contract.AddLine(Guid.NewGuid(), -1m, Jan));
    }
}
