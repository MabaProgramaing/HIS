using GreenLand.Application.Features.Inventory.SupplierContracts;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.SupplierContracts;

/// <summary>
/// Spec §43's mandatory "Supplier Contract Variance" scenario: a purchase order priced away from the
/// contract in force is flagged, with the contract reference preserved, and is not blocked.
///
/// Alongside it, the §27.3 control that an expired contract is never treated as active.
/// </summary>
public class ContractPriceVarianceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;
    private readonly Guid _itemId;

    private static readonly DateOnly Jan = new(2026, 1, 1);
    private static readonly DateOnly Jun = new(2026, 6, 1);

    public ContractPriceVarianceTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        var item = Item.Create("ITM1", "Item One", category.Id, uom.Id);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _supplierId = supplier.Id;
        _warehouseId = warehouse.Id;
        _itemId = item.Id;
    }

    private SupplierContract SeedContract(
        decimal price, DateOnly? effectiveTo = null, Guid? facilityWarehouseId = null, bool activate = true)
    {
        var contract = SupplierContract.Create(
            $"CT-{Guid.NewGuid():N}"[..12], _supplierId, "JOD", Jan, effectiveTo,
            facilityWarehouseId: facilityWarehouseId);

        var line = contract.AddLine(_itemId, price, Jan);

        if (activate)
            contract.Activate();

        _fixture.DbContext.SupplierContracts.Add(contract);
        _fixture.DbContext.SupplierContractLines.Add(line);
        _fixture.DbContext.SaveChanges();

        return contract;
    }

    private PurchaseOrder SeedOrder(decimal unitCost, decimal quantity = 10m)
    {
        var order = PurchaseOrder.Create(_ => $"PO-{Guid.NewGuid():N}"[..12], _supplierId, _warehouseId);
        order.AddLine(_itemId, quantity, unitCost: unitCost);

        _fixture.DbContext.PurchaseOrders.Add(order);
        _fixture.DbContext.SaveChanges();

        return order;
    }

    private Task PriceAsync(PurchaseOrder order, DateOnly? onDate = null) =>
        ContractPricingService.ApplyAsync(_fixture.DbContext, order, onDate ?? Jun, CancellationToken.None);

    // ---- The §43 scenario -------------------------------------------------------------------------

    [Fact]
    public async Task APriceAboveTheContract_IsFlaggedWithTheContractReferencePreserved()
    {
        var contract = SeedContract(5m);
        var order = SeedOrder(6m);

        await PriceAsync(order);

        var line = order.Lines.Single();
        Assert.True(line.HasPriceVariance);
        Assert.Equal(contract.Id, line.SupplierContractId);
        Assert.Equal(5m, line.ContractPrice);
        Assert.Equal(20m, line.PriceVariancePercent);
    }

    [Fact]
    public async Task AFlaggedLine_DoesNotBlockTheOrder()
    {
        // Flag, do not block: a buyer may have a legitimate reason to pay off-contract, and refusing
        // the order would push the work outside the system.
        SeedContract(5m);
        var order = SeedOrder(6m);

        await PriceAsync(order);

        Assert.Equal(PurchaseOrderStatus.Draft, order.Status);
        Assert.Equal(6m, order.Lines.Single().UnitCost);
    }

    [Fact]
    public async Task AFlaggedLine_RaisesTheVarianceEvent()
    {
        SeedContract(5m);
        var order = SeedOrder(6m);

        await PriceAsync(order);

        Assert.Contains(order.DomainEvents, e => e.GetType().Name == "PurchaseOrderPriceVarianceDetectedDomainEvent");
    }

    [Fact]
    public async Task APriceOnContract_IsRecordedWithoutBeingFlagged()
    {
        var contract = SeedContract(5m);
        var order = SeedOrder(5m);

        await PriceAsync(order);

        var line = order.Lines.Single();
        Assert.False(line.HasPriceVariance);
        Assert.Equal(contract.Id, line.SupplierContractId);
        Assert.Equal(0m, line.PriceVariancePercent);
    }

    [Fact]
    public async Task ASmallDeparture_StaysInsideTolerance()
    {
        // Rounding and currency conversion are not commercial decisions worth a buyer's time.
        SeedContract(5m);
        var order = SeedOrder(5.10m);

        await PriceAsync(order);

        Assert.False(order.Lines.Single().HasPriceVariance);
        Assert.Equal(2m, order.Lines.Single().PriceVariancePercent);
    }

    [Fact]
    public async Task APriceBelowTheContract_IsAlsoFlagged()
    {
        // A price well under contract is as worth knowing about as one over it -- it usually means
        // the wrong item, the wrong unit, or a contract nobody has updated.
        SeedContract(5m);
        var order = SeedOrder(2m);

        await PriceAsync(order);

        var line = order.Lines.Single();
        Assert.True(line.HasPriceVariance);
        Assert.Equal(-60m, line.PriceVariancePercent);
    }

    // ---- §27.3: an expired contract is not active --------------------------------------------------

    [Fact]
    public async Task AnExpiredContract_IsNotPricedAgainst()
    {
        SeedContract(5m, effectiveTo: new DateOnly(2026, 3, 31));
        var order = SeedOrder(6m);

        await PriceAsync(order, Jun);

        var line = order.Lines.Single();
        Assert.False(line.HasPriceVariance);
        Assert.Null(line.SupplierContractId);
        Assert.Null(line.ContractPrice);
    }

    [Fact]
    public async Task ADraftContract_IsNotPricedAgainst()
    {
        SeedContract(5m, activate: false);
        var order = SeedOrder(6m);

        await PriceAsync(order);

        Assert.Null(order.Lines.Single().SupplierContractId);
    }

    [Fact]
    public async Task AnOrderWithNoContractAtAll_RecordsNothing()
    {
        // Distinguishable from "on contract": no contract reference at all, rather than a variance
        // of zero, so the two cases do not blur together in the report.
        var order = SeedOrder(6m);

        await PriceAsync(order);

        var line = order.Lines.Single();
        Assert.Null(line.SupplierContractId);
        Assert.False(line.HasPriceVariance);
    }

    [Fact]
    public async Task AFacilityContract_TakesPrecedenceOverAGroupWideOne()
    {
        // The whole reason to negotiate a facility price is that it should win where it applies.
        SeedContract(5m);
        SeedContract(4m, facilityWarehouseId: _warehouseId);
        var order = SeedOrder(4m);

        await PriceAsync(order);

        var line = order.Lines.Single();
        Assert.Equal(4m, line.ContractPrice);
        Assert.False(line.HasPriceVariance);
    }

    [Fact]
    public async Task AVolumeBreak_IsHonouredWhenTheQuantityQualifies()
    {
        var contract = SupplierContract.Create("CT-VOL", _supplierId, "JOD", Jan);
        var line = contract.AddLine(_itemId, 5m, Jan);
        var vb = line.AddVolumeBreak(100m, 4m);
        contract.Activate();

        _fixture.DbContext.SupplierContracts.Add(contract);
        _fixture.DbContext.SupplierContractLines.Add(line);
        _fixture.DbContext.SupplierContractVolumeBreaks.Add(vb);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var order = SeedOrder(4m, quantity: 150m);

        await PriceAsync(order);

        // Priced at the break, so ordering 150 at 4 is on contract rather than 20% under it.
        Assert.Equal(4m, order.Lines.Single().ContractPrice);
        Assert.False(order.Lines.Single().HasPriceVariance);
    }

    // ---- Supplier standing (spec §26.1) -----------------------------------------------------------

    [Fact]
    public void SuspendingASupplier_RecordsTheDateAndReasonAndBarsOrdering()
    {
        var supplier = Supplier.Create("SUP2", "Supplier Two");

        supplier.SetStanding(SupplierStanding.Suspended, Jun, "Two failed quality audits.");

        Assert.True(supplier.IsBarredFromOrdering);
        Assert.Equal(Jun, supplier.StandingEffectiveFrom);
        Assert.Equal("Two failed quality audits.", supplier.StandingReason);

        // Distinct from deactivation: the record is still live, the supplier is merely sanctioned.
        Assert.True(supplier.IsActive);
    }

    [Fact]
    public void RestoringASupplier_ClearsTheSanction()
    {
        var supplier = Supplier.Create("SUP2", "Supplier Two");
        supplier.SetStanding(SupplierStanding.Blacklisted, Jan, "Counterfeit goods supplied.");

        supplier.SetStanding(SupplierStanding.Approved, Jun, null);

        Assert.False(supplier.IsBarredFromOrdering);
        Assert.Null(supplier.StandingReason);
        Assert.Null(supplier.StandingEffectiveFrom);
    }

    [Fact]
    public void SanctioningASupplier_RequiresAReason()
    {
        var supplier = Supplier.Create("SUP2", "Supplier Two");

        Assert.Throws<ArgumentException>(() => supplier.SetStanding(SupplierStanding.Suspended, Jun, "  "));
    }

    [Fact]
    public void ARestrictedSupplier_MayStillBeOrderedFrom()
    {
        // Restricted records a concern being worked through; it is not a reason to stop buying.
        var supplier = Supplier.Create("SUP2", "Supplier Two");

        supplier.SetStanding(SupplierStanding.Restricted, Jun, "Late deliveries under review.");

        Assert.False(supplier.IsBarredFromOrdering);
    }

    public void Dispose() => _fixture.Dispose();
}
