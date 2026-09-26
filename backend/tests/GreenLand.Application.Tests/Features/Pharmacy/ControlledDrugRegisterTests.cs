using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
// Inventory has a ReturnDisposition of its own for supplier returns; these tests mean the pharmacy
// one -- what happens to medication a ward hands back.
using ReturnDisposition = GreenLand.Domain.Entities.Pharmacy.ReturnDisposition;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The controlled-drug accountability layer end to end (spec §22, §53.3): dispense a controlled drug,
/// waste part of it with a witness, count the cupboard, and have the register and the count agree --
/// or say loudly that they do not.
/// </summary>
public class ControlledDrugRegisterTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private ControlledDrugRegistrar Registrar() => new(_fixture.DbContext);

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), Registrar(),
            _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    private RecordPharmacyReturnCommandHandler ReturnHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), Registrar(),
            _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new PharmacyUnitConversionService(_fixture.DbContext), PharmacyTestData.ReturnPolicies(_fixture));

    private RecordControlledReconciliationCommandHandler ReconcileHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, _currentUser, _clock);

    [Fact]
    public async Task DispensingAControlledDrug_PostsAnIssueToTheRegister()
    {
        var world = await BuildAsync();

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 4m, world.LotId)],
                CheckedByUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var entry = await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking().SingleAsync();

        Assert.Equal(ControlledRegisterEntryType.IssueToPatient, entry.EntryType);
        Assert.Equal(4m, entry.Quantity);
        Assert.Equal(-4m, entry.SignedQuantity);
        // The custody entry names the Inventory movement it corresponds to, so the two reconcile.
        Assert.NotNull(entry.InventoryTransactionId);
        Assert.Equal(world.PatientId, entry.PatientId);
    }

    [Fact]
    public async Task DispensingAnUncontrolledDrug_PostsNothingToTheRegister()
    {
        // The register is a legal layer for one class of medication, not a second audit log.
        var world = await BuildAsync(isControlled: false);

        await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 4m, world.LotId)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.False(await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking().AnyAsync());
    }

    [Fact]
    public async Task WastingAControlledReturn_PostsAWitnessedWasteEntry()
    {
        var world = await BuildAsync();
        var dispenseId = await DispenseAsync(world, 4m);

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().FirstAsync(l => l.DispenseId == dispenseId);

        var result = await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                dispenseId,
                [new PharmacyReturnLineInput(line.Id, 1m, ReturnDisposition.Waste, world.WasteReasonId)],
                WitnessUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var waste = await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking()
            .SingleAsync(e => e.EntryType == ControlledRegisterEntryType.Waste);

        Assert.Equal(world.WitnessId, waste.WitnessUserId);
        Assert.Equal(world.WasteReasonId, waste.ReasonItemId);
        Assert.Equal(-1m, waste.SignedQuantity);
    }

    [Fact]
    public async Task RestockingAControlledReturn_PostsAnInboundEntry()
    {
        var world = await BuildAsync();
        var dispenseId = await DispenseAsync(world, 4m);

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().FirstAsync(l => l.DispenseId == dispenseId);

        await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                dispenseId, [new PharmacyReturnLineInput(line.Id, 2m, ReturnDisposition.Restock)],
                WitnessUserId: world.WitnessId),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var received = await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking()
            .SingleAsync(e => e.EntryType == ControlledRegisterEntryType.ReturnReceived);

        Assert.Equal(2m, received.SignedQuantity);
    }

    [Fact]
    public async Task Register_ReportsAClosingBalanceThatFollowsTheCustodyEvents()
    {
        var world = await BuildAsync(openingBalance: 20m);
        var dispenseId = await DispenseAsync(world, 4m);

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().FirstAsync(l => l.DispenseId == dispenseId);

        await ReturnHandler().Handle(
            new RecordPharmacyReturnCommand(
                dispenseId, [new PharmacyReturnLineInput(line.Id, 1m, ReturnDisposition.Restock)],
                WitnessUserId: world.WitnessId),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetControlledRegisterQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(
            new GetControlledRegisterQuery(
                world.LocationId, world.ProductId,
                new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 6, 1, 23, 59, 0, TimeSpan.Zero)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        // Opening 20, issued 4, one back: 17.
        Assert.Equal(20m, result.Value.OpeningBalance);
        Assert.Equal(17m, result.Value.ClosingBalance);
        Assert.Equal(2, result.Value.Entries.Count);
        Assert.Equal(17m, result.Value.Entries[^1].RunningBalance);
    }

    [Fact]
    public async Task Reconciliation_MatchingTheRegister_IsBalancedAndRaisesNoDiscrepancy()
    {
        var world = await BuildAsync(openingBalance: 20m);
        await DispenseAsync(world, 4m);

        var result = await ReconcileHandler().Handle(
            new RecordControlledReconciliationCommand(
                world.LocationId, world.ProductId,
                new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 6, 1, 23, 59, 0, TimeSpan.Zero),
                CountedClosingBalance: 16m,
                WitnessUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var reconciliation = await _fixture.DbContext.ControlledDrugReconciliations.AsNoTracking()
            .SingleAsync(r => r.Id == result.Value);

        Assert.Equal(ControlledReconciliationStatus.Balanced, reconciliation.Status);
        Assert.Equal(16m, reconciliation.ExpectedClosingBalance);
        Assert.False(await _fixture.DbContext.ControlledDrugDiscrepancies.AsNoTracking().AnyAsync());
    }

    [Fact]
    public async Task Reconciliation_WithAShortfall_RaisesADiscrepancyImmediately()
    {
        // Leaving the variance for a later manual step is how a shortfall goes unexplained.
        var world = await BuildAsync(openingBalance: 20m);
        await DispenseAsync(world, 4m);

        var result = await ReconcileHandler().Handle(
            new RecordControlledReconciliationCommand(
                world.LocationId, world.ProductId,
                new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 6, 1, 23, 59, 0, TimeSpan.Zero),
                CountedClosingBalance: 14m,
                WitnessUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var discrepancy = await _fixture.DbContext.ControlledDrugDiscrepancies.AsNoTracking().SingleAsync();

        Assert.Equal(-2m, discrepancy.Variance);
        Assert.True(discrepancy.IsShortfall);
        Assert.Equal(ControlledDiscrepancyStatus.Open, discrepancy.Status);
    }

    [Fact]
    public async Task Reconciliation_CannotBeClosedWhileItsDiscrepancyIsOpen()
    {
        var world = await BuildAsync(openingBalance: 20m);
        await DispenseAsync(world, 4m);

        var reconciliation = await ReconcileHandler().Handle(
            new RecordControlledReconciliationCommand(
                world.LocationId, world.ProductId,
                new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 6, 1, 23, 59, 0, TimeSpan.Zero),
                CountedClosingBalance: 14m, WitnessUserId: world.WitnessId),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var close = new CloseControlledReconciliationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var blocked = await close.Handle(new CloseControlledReconciliationCommand(reconciliation.Value), CancellationToken.None);

        Assert.True(blocked.IsFailure);
        Assert.Equal("ControlledReconciliation.CannotClose", blocked.FirstError.Code);

        // Resolve the variance, then it closes. Investigated by somebody other than the person whose
        // count produced it: the counter cannot close its own discrepancy (spec §47; HIS-099).
        var discrepancy = await _fixture.DbContext.ControlledDrugDiscrepancies.AsNoTracking().SingleAsync();
        var counterId = _currentUser.UserId;
        _currentUser.UserId = world.WitnessId;
        var resolveHandler = new DiscrepancyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

        var resolved = await resolveHandler.Handle(
            new ResolveDiscrepancyCommand(discrepancy.Id, world.ResolutionReasonId, "Waste from the night shift was not recorded."),
            CancellationToken.None);

        Assert.True(resolved.IsSuccess, resolved.IsFailure ? resolved.FirstError.Message : null);
        _currentUser.UserId = counterId;
        _fixture.DbContext.ChangeTracker.Clear();

        var closed = await close.Handle(new CloseControlledReconciliationCommand(reconciliation.Value), CancellationToken.None);

        Assert.True(closed.IsSuccess);
    }

    [Fact]
    public async Task Reconciliation_OfAnUncontrolledMedication_IsRefused()
    {
        var world = await BuildAsync(isControlled: false);

        var result = await ReconcileHandler().Handle(
            new RecordControlledReconciliationCommand(
                world.LocationId, world.ProductId,
                new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 6, 1, 23, 59, 0, TimeSpan.Zero),
                CountedClosingBalance: 10m, WitnessUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ControlledReconciliation.NotControlled", result.FirstError.Code);
    }

    [Fact]
    public async Task Reconciliation_AtAnUnauthorizedLocation_IsRefused()
    {
        var world = await BuildAsync(locationAllowsControlled: false);

        var result = await ReconcileHandler().Handle(
            new RecordControlledReconciliationCommand(
                world.LocationId, world.ProductId,
                new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 6, 1, 23, 59, 0, TimeSpan.Zero),
                CountedClosingBalance: 10m, WitnessUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ControlledReconciliation.LocationNotAuthorized", result.FirstError.Code);
    }

    // ---- Fixture -----------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId, Guid ProductId, Guid LocationId, Guid LotId, Guid WitnessId,
        Guid PatientId, Guid WasteReasonId, Guid ResolutionReasonId);

    private async Task<Guid> DispenseAsync(World world, decimal quantity)
    {
        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, quantity, world.LotId)],
                CheckedByUserId: world.WitnessId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<World> BuildAsync(
        bool isControlled = true, bool locationAllowsControlled = true, decimal openingBalance = 0m)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var wasteCatalog = ClinicalCatalog.Create("reason-pharmacy-waste", "Waste Reasons", null, null, isSystem: true);
        var resolutionCatalog = ClinicalCatalog.Create(
            "reason-controlled-discrepancy", "Discrepancy Resolutions", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.AddRange(wasteCatalog, resolutionCatalog);
        await _fixture.DbContext.SaveChangesAsync();

        var wasteReason = ClinicalCatalogItem.Create(wasteCatalog.Id, "PARTIAL-DOSE", "Partial dose remainder");
        var resolutionReason = ClinicalCatalogItem.Create(resolutionCatalog.Id, "UNRECORDED-WASTE", "Waste not recorded at the time");
        _fixture.DbContext.ClinicalCatalogItems.AddRange(wasteReason, resolutionReason);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var witness = AppUser.Create(
            "witness", "hash", PersonName.Create("Wit", "Ness"), ContactInfo.Create("witness@example.test"));
        _fixture.DbContext.AppUsers.AddRange(pharmacist, witness);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-CD", "Controlled Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "CD", "Controlled Cupboard", PharmacyServiceType.Inpatient, warehouse.Id,
            allowsControlledDrugs: locationAllowsControlled);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create(
            "MORPH-10", "Morphine 10 mg", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: isControlled,
            controlledCategoryItemId: isControlled ? catalogs.ControlledCategoryId : null);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "MORPH-A", "Morphine sulfate", item.Id, 10m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-CD", new DateOnly(2027, 6, 30));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 100m));

        // The register's opening balance is itself a custody event, posted before the shift begins.
        if (openingBalance > 0)
        {
            _fixture.DbContext.ControlledDrugRegisterEntries.Add(ControlledDrugRegisterEntry.Create(
                location.Id, concept.Id, product.Id, ControlledRegisterEntryType.OpeningBalance,
                openingBalance, new DateTimeOffset(2026, 5, 31, 23, 0, 0, TimeSpan.Zero), pharmacist.Id));
        }

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Morphine", "10 mg", MedicationRoute.IV, "PRN",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Morphine 10 mg", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id);
        order.AssignToLocation(location.Id);
        order.MarkReadyForPreparation(DateTimeOffset.UtcNow);
        _fixture.DbContext.PharmacyOrders.Add(order);

        _fixture.DbContext.PharmacyVerifications.Add(PharmacyVerification.Create(
            order.Id, 1, pharmacist.Id, VerificationOutcome.Verified, _clock.UtcNow));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            order.Id, product.Id, location.Id, lot.Id, witness.Id, patient.Id, wasteReason.Id, resolutionReason.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
