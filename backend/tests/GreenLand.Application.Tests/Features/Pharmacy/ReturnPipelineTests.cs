using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
// Inventory has a ReturnDisposition of its own for supplier returns; these tests mean the pharmacy
// one -- what happens to medication a ward hands back (Restock/Waste/Quarantine).
using ReturnDisposition = GreenLand.Domain.Entities.Pharmacy.ReturnDisposition;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The return half of the dispense-to-return lifecycle (spec §28, §53.3): what comes back either
/// goes onto the shelf through Inventory or is destroyed with a witness -- never quietly both.
/// </summary>
public class ReturnPipelineTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private ControlledDrugRegistrar Registrar() => new(_fixture.DbContext);

    private RecordPharmacyReturnCommandHandler ReturnHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), Registrar(),
            _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new PharmacyUnitConversionService(_fixture.DbContext), PharmacyTestData.ReturnPolicies(_fixture));

    [Fact]
    public async Task Restock_PutsQuantityBackAndFreesTheOrderRemainder()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        var result = await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                world.DispenseId,
                [new PharmacyReturnLineInput(world.DispenseLineId, 5m, ReturnDisposition.Restock)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var available = await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None);
        Assert.Equal(85m, available);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == world.OrderId);
        Assert.Equal(15m, order.DispensedQuantity);
        Assert.Equal(15m, order.RemainingQuantity);

        var line = await _fixture.DbContext.PharmacyReturnLines.AsNoTracking().FirstAsync();
        Assert.NotNull(line.InventoryTransactionId);
    }

    [Fact]
    public async Task Waste_DoesNotPutQuantityBackAndNeedsAWitness()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        var withoutWitness = await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                world.DispenseId,
                [new PharmacyReturnLineInput(world.DispenseLineId, 5m, ReturnDisposition.Waste, world.ReasonItemId)]),
            CancellationToken.None);

        Assert.True(withoutWitness.IsFailure);
        Assert.Equal("Return.WitnessRequired", withoutWitness.FirstError.Code);

        var result = await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                world.DispenseId,
                [new PharmacyReturnLineInput(world.DispenseLineId, 5m, ReturnDisposition.Waste, world.ReasonItemId)],
                WitnessUserId: world.WitnessUserId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Wasted quantity is gone: it neither returns to stock nor frees the order's remainder.
        var available = await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None);
        Assert.Equal(80m, available);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == world.OrderId);
        Assert.Equal(20m, order.DispensedQuantity);
    }

    [Fact]
    public async Task Return_MoreThanWasDispensed_IsRefused()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        var result = await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                world.DispenseId,
                [new PharmacyReturnLineInput(world.DispenseLineId, 25m, ReturnDisposition.Restock)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Return.ExceedsDispensed", result.FirstError.Code);
    }

    [Fact]
    public async Task Return_TwiceBeyondTheDispensedQuantity_IsRefused()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                world.DispenseId, [new PharmacyReturnLineInput(world.DispenseLineId, 15m, ReturnDisposition.Restock)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                world.DispenseId, [new PharmacyReturnLineInput(world.DispenseLineId, 10m, ReturnDisposition.Restock)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Return.ExceedsDispensed", result.FirstError.Code);
    }

    [Fact]
    public async Task Restock_OfAnExpiredLot_IsRefused()
    {
        // The medication may come back, but never into available stock (spec §10, §28).
        var world = await BuildDispensedWorldAsync(
            dispensedQuantity: 20m, requestedQuantity: 30m, lotExpiry: new DateOnly(2026, 5, 1));

        var result = await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                world.DispenseId, [new PharmacyReturnLineInput(world.DispenseLineId, 5m, ReturnDisposition.Restock)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Return.NotRestockable", result.FirstError.Code);
    }

    [Fact]
    public async Task Return_AgainstADispenseThatNeverIssuedStock_IsRefused()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        var draft = Dispense.Create(
            "DISP-DRAFT", world.OrderId, world.PatientId, world.EncounterId, world.LocationId, _currentUser.UserId!.Value);
        _fixture.DbContext.Dispenses.Add(draft);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                draft.Id, [new PharmacyReturnLineInput(world.DispenseLineId, 5m, ReturnDisposition.Restock)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.NotFinalized", result.FirstError.Code);
    }

    [Fact]
    public async Task ReturnableLines_ReportRemainingQuantityAndRestockEligibility()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                world.DispenseId, [new PharmacyReturnLineInput(world.DispenseLineId, 5m, ReturnDisposition.Restock)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetReturnableLinesQueryHandler(_fixture.DbContext, _clock, PharmacyTestData.ReturnPolicies(_fixture));
        var result = await handler.Handle(new GetReturnableLinesQuery(world.DispenseId), CancellationToken.None);

        var line = Assert.Single(result.Value);
        Assert.Equal(20m, line.DispensedQuantity);
        Assert.Equal(5m, line.AlreadyReturnedQuantity);
        Assert.Equal(15m, line.ReturnableQuantity);
        Assert.True(line.CanRestock);
        Assert.Null(line.RestockBlockedReason);
    }

    [Fact]
    public async Task ReturnableLines_ExplainWhyARecalledLotCannotBeRestocked()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        var lot = await _fixture.DbContext.StockLots.FirstAsync(l => l.Id == world.LotId);
        lot.BlockForRecall();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetReturnableLinesQueryHandler(_fixture.DbContext, _clock, PharmacyTestData.ReturnPolicies(_fixture));
        var result = await handler.Handle(new GetReturnableLinesQuery(world.DispenseId), CancellationToken.None);

        var line = Assert.Single(result.Value);
        Assert.False(line.CanRestock);
        Assert.Contains("recall", line.RestockBlockedReason!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Reconciliation_ShowsDispensedReturnedAndWastedSideBySide()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                world.DispenseId,
                [new PharmacyReturnLineInput(world.DispenseLineId, 4m, ReturnDisposition.Waste, world.ReasonItemId)],
                WitnessUserId: world.WitnessUserId),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetOrderFulfilmentReconciliationQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new GetOrderFulfilmentReconciliationQuery(world.OrderId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(20m, result.Value.DispensedQuantity);
        Assert.Equal(4m, result.Value.ReturnedQuantity);
        Assert.Equal(4m, result.Value.WastedQuantity);
        // Nothing was handed to the ward, so the view says the dispense is still in the pharmacy.
        Assert.True(result.Value.HasUndeliveredDispense);
    }

    [Fact]
    public async Task MarkDelivered_RecordsTheWardHandOff()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        var handler = new MarkDispenseDeliveredCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await handler.Handle(
            new MarkDispenseDeliveredCommand(world.DispenseId, world.WitnessUserId, "handed to ward 3"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var dispense = await _fixture.DbContext.Dispenses.AsNoTracking().FirstAsync(d => d.Id == world.DispenseId);
        Assert.NotNull(dispense.DeliveredAt);
        Assert.Equal(world.WitnessUserId, dispense.ReceivedByUserId);
    }

    // ---- Fixture -----------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId,
        Guid DispenseId,
        Guid DispenseLineId,
        Guid ItemId,
        Guid WarehouseId,
        Guid LocationId,
        Guid LotId,
        Guid PatientId,
        Guid EncounterId,
        Guid WitnessUserId,
        Guid ReasonItemId);

    private async Task<World> BuildDispensedWorldAsync(
        decimal dispensedQuantity, decimal requestedQuantity, DateOnly? lotExpiry = null)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var reasonCatalog = ClinicalCatalog.Create("reason-pharmacy-waste", "Waste Reasons", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.Add(reasonCatalog);
        await _fixture.DbContext.SaveChangesAsync();

        var reason = ClinicalCatalogItem.Create(reasonCatalog.Id, "DAMAGED", "Damaged in transit");
        _fixture.DbContext.ClinicalCatalogItems.Add(reason);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var witness = AppUser.Create(
            "witness", "hash", PersonName.Create("Wit", "Ness"), ContactInfo.Create("witness@example.test"));
        _fixture.DbContext.AppUsers.AddRange(pharmacist, witness);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Medication review", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 20m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var expiry = lotExpiry ?? new DateOnly(2027, 1, 31);
        var lot = StockLot.Create(item.Id, "LOT-A", expiry);
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        // 100 on hand minus what the dispense already took off the shelf.
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 100m - dispensedQuantity));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id, requestedQuantity: requestedQuantity);
        order.AssignToLocation(location.Id);
        order.MarkReadyForPreparation(DateTimeOffset.UtcNow);
        order.RecordDispensed(dispensedQuantity, DateTimeOffset.UtcNow);
        _fixture.DbContext.PharmacyOrders.Add(order);

        var dispense = Dispense.Create(
            "DISP-2026-000001", order.Id, patient.Id, encounter.Id, location.Id, pharmacist.Id);
        _fixture.DbContext.Dispenses.Add(dispense);

        var line = DispenseLine.Create(
            dispense.Id, concept.Id, product.Id, item.Id, dispensedQuantity, lot.Id);
        line.StampLot("LOT-A", expiry);

        // One lot, stated as one share (HIS-144): a line that names a lot has to say which lots it
        // drew on, or the guard refuses the save.
        line.AllocateLots([new LotShare(lot.Id, dispensedQuantity, 1, "LOT-A", expiry)]);

        _fixture.DbContext.DispenseLines.Add(line);

        // A real ledger row, because the dispense line's transaction id is a foreign key -- and
        // because the return's restock has to land on a balance the issue actually moved.
        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, item.Id, warehouse.Id, dispensedQuantity, null,
            line.StockSourceKey, "PHARMACY-DISPENSE", lotNumber: "LOT-A", expiryDate: expiry, stockLotId: lot.Id);
        _fixture.DbContext.InventoryTransactions.Add(issue);
        await _fixture.DbContext.SaveChangesAsync();

        line.AttachInventoryTransaction(issue.Id);

        dispense.BeginStockCommit();
        dispense.CompleteStockCommit(_clock.UtcNow, isComplete: false);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            order.Id, dispense.Id, line.Id, item.Id, warehouse.Id, location.Id, lot.Id,
            patient.Id, encounter.Id, witness.Id, reason.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
