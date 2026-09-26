using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using Microsoft.Extensions.Options;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The end-to-end path the spec calls out as the critical scenario (§53.3): verified order → stock
/// issue → dispense, with the traceability and the replay-safety it demands.
/// </summary>
public class DispensingPipelineTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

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

    private VerifyPharmacyOrderCommandHandler VerifyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));

    [Fact]
    public async Task Finalize_VerifiedOrder_IssuesStockAndRecordsTheTransactionOnTheLine()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m);
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking()
            .FirstAsync(l => l.DispenseId == result.Value);

        Assert.NotNull(line.InventoryTransactionId);
        Assert.Equal("LOT-A", line.LotNumber);
        Assert.Equal(new DateOnly(2027, 1, 31), line.ExpiryDate);

        var transaction = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .FirstAsync(t => t.Id == line.InventoryTransactionId);

        Assert.Equal(InventoryTransactionType.Issue, transaction.Type);
        Assert.Equal(20m, transaction.Quantity);

        var available = await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None);
        Assert.Equal(80m, available);
    }

    [Fact]
    public async Task Finalize_UnverifiedOrder_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.OrderNotReady", result.FirstError.Code);
    }

    [Fact]
    public async Task Finalize_AfterTheOrderWasAmended_IsRefused()
    {
        // The verification belongs to the previous version; dispensing it would fill unreviewed text.
        var world = await BuildWorldAsync(onHandQuantity: 100m);
        await VerifyAsync(world);

        var order = await _fixture.DbContext.PharmacyOrders.FirstAsync(o => o.Id == world.OrderId);
        var amended = order.Amend(
            DateTimeOffset.UtcNow,
            "Amoxicillin 250 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1),
            order.MedicationConceptId, "250 mg", 250m, null, "TDS", null, OrderPriority.Routine, null);
        _fixture.DbContext.PharmacyOrders.Add(amended);
        amended.MarkReadyForPreparation(DateTimeOffset.UtcNow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(amended.Id, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.NotVerified", result.FirstError.Code);
    }

    [Fact]
    public async Task Finalize_AgainstADiscontinuedPharmacyOrder_IsRefusedWithoutARetrospectiveReason()
    {
        // Spec §15: a discontinued order stops future dispensing. The refusal names the way through
        // rather than the generic "not ready", because a pharmacist holding a dose that already left
        // the shelf needs to know there is a path.
        var world = await BuildWorldAsync(onHandQuantity: 100m);
        await VerifyAsync(world);
        await DiscontinueAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.OrderDiscontinued", result.FirstError.Code);
    }

    [Fact]
    public async Task Finalize_AgainstADiscontinuedPharmacyOrder_NeedsThePermissionAndACodedReason()
    {
        // Spec §24's controlled retrospective correction: the permission and the coded reason are
        // both required, and the reason is recorded on the dispense so the exception is countable.
        var world = await BuildWorldAsync(onHandQuantity: 100m);
        await VerifyAsync(world);
        await DiscontinueAsync(world);
        var reasonId = await SeedRetrospectiveReasonAsync();

        _currentUser.GrantedPermissions = ["pharmacy:dispensing:dispense"];

        var refused = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)],
                RetrospectiveCorrectionReasonItemId: reasonId),
            CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("Dispense.RetrospectiveCorrectionNotAllowed", refused.FirstError.Code);

        _currentUser.GrantedPermissions = ["pharmacy:dispensing:dispense", "pharmacy:dispensing:retrospective-correction"];

        var allowed = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)],
                RetrospectiveCorrectionReasonItemId: reasonId),
            CancellationToken.None);

        Assert.True(allowed.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var dispense = await _fixture.DbContext.Dispenses.AsNoTracking().FirstAsync(d => d.Id == allowed.Value);
        Assert.Equal(reasonId, dispense.RetrospectiveCorrectionReasonItemId);

        // The correction does not put the order back in play.
        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == world.OrderId);
        Assert.Equal(PharmacyOrderStatus.Discontinued, order.Status);
        Assert.Equal(20m, order.DispensedQuantity);
    }

    private async Task DiscontinueAsync(World world)
    {
        var order = await _fixture.DbContext.PharmacyOrders.FirstAsync(o => o.Id == world.OrderId);
        order.MarkReadyForPreparation(_clock.UtcNow);
        order.Discontinue(_clock.UtcNow, "Course stopped");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> SeedRetrospectiveReasonAsync()
    {
        var catalog = ClinicalCatalog.Create(
            FinalizeDispenseCommandHandler.RetrospectiveCorrectionReasonCatalog,
            "Retrospective Dispense Reasons", null, null);
        _fixture.DbContext.ClinicalCatalogs.Add(catalog);
        await _fixture.DbContext.SaveChangesAsync();

        var item = ClinicalCatalogItem.Create(
            catalog.Id, "DOSE-GIVEN-BEFORE-STOP", "Dose left the shelf before the stop reached pharmacy");
        _fixture.DbContext.ClinicalCatalogItems.Add(item);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return item.Id;
    }

    [Fact]
    public async Task Finalize_MoreThanTheRemainingQuantity_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m, requestedQuantity: 20m);
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 30m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.ExceedsRemaining", result.FirstError.Code);
    }

    [Fact]
    public async Task Finalize_MoreThanIsOnHand_LeavesTheDispensePendingAndCommitsNothing()
    {
        var world = await BuildWorldAsync(onHandQuantity: 5m);
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        // Since HIS-075 a refusal by Inventory is not a failure of the command: rolling the
        // transaction back would throw the dispense away along with the reason it was refused.
        // The dispense is recorded, pending, with the refusal on it, and "Retry issue" re-sends it.
        Assert.True(result.IsSuccess);

        var dispense = await _fixture.DbContext.Dispenses.AsNoTracking().SingleAsync(d => d.Id == result.Value);

        Assert.Equal(DispenseStatus.StockIssuePending, dispense.Status);
        Assert.Contains("Stock.InsufficientStock", dispense.StockCommitError);
        Assert.Equal(1, dispense.StockIssueAttemptCount);

        var issued = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .AnyAsync(t => t.Type == InventoryTransactionType.Issue);

        Assert.False(issued);
    }

    [Fact]
    public async Task Finalize_ExpiredLot_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m, lotExpiry: new DateOnly(2026, 5, 1));
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        // Since HIS-073 the pharmacy refuses the lot itself, before Inventory would (Stock.LotExpired):
        // an expired lot is not a candidate at all.
        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.LotNotEligible", result.FirstError.Code);
    }

    [Fact]
    public async Task Finalize_RecalledLot_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m);
        await VerifyAsync(world);

        var lot = await _fixture.DbContext.StockLots.FirstAsync(l => l.Id == world.LotId);
        lot.BlockForRecall();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        // Since HIS-073 the pharmacy refuses the lot itself, before Inventory would (Stock.LotRecallBlocked).
        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.LotNotEligible", result.FirstError.Code);
    }

    [Fact]
    public async Task Finalize_PartialFill_LeavesTheOrderPartiallyDispensed()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m, requestedQuantity: 30m);
        await VerifyAsync(world);

        await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == world.OrderId);

        Assert.Equal(PharmacyOrderStatus.PartiallyDispensed, order.Status);
        Assert.Equal(20m, order.RemainingQuantity);
    }

    [Fact]
    public async Task Finalize_RemainderAfterAPartialFill_CompletesTheOrder()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m, requestedQuantity: 30m);
        await VerifyAsync(world);

        await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == world.OrderId);

        Assert.Equal(PharmacyOrderStatus.Dispensed, order.Status);
        Assert.Equal(30m, order.DispensedQuantity);
    }

    [Fact]
    public async Task Finalize_OpenClarification_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m);
        await VerifyAsync(world);

        _fixture.DbContext.PrescriberClarifications.Add(PrescriberClarification.Create(
            world.OrderId, 1, VerificationIssueType.DoseOutOfRange, "Is 2 g intended?",
            _currentUser.UserId!.Value, _clock.UtcNow));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.OpenClarification", result.FirstError.Code);
    }

    [Fact]
    public async Task Finalize_ControlledMedicationAtAnUnauthorizedLocation_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 100m, isControlled: true);
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.LocationNotAuthorizedForControlled", result.FirstError.Code);
    }

    [Fact]
    public async Task IssueAsync_ReplayedWithTheSameSourceKey_PostsOneMovement()
    {
        // At-least-once transport must not become at-least-once stock movement (spec §51, §53.5).
        var world = await BuildWorldAsync(onHandQuantity: 100m);
        var gateway = Gateway();
        var request = new StockIssueRequest(world.ItemId, world.WarehouseId, 20m, "PHARM-DL-REPLAY", StockLotId: world.LotId);

        var first = await gateway.IssueAsync(request, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await Gateway().IssueAsync(request, CancellationToken.None);

        Assert.Equal(first.Value, second.Value);

        var count = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .CountAsync(t => t.ReferenceNumber == "PHARM-DL-REPLAY");

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task GetEligibleLots_OrdersByEarliestExpiryAndExcludesIneligibleStock()
    {
        var world = await BuildWorldAsync(onHandQuantity: 50m);

        var later = await AddLotAsync(world, "LOT-B", new DateOnly(2028, 1, 31), 40m);
        var expired = await AddLotAsync(world, "LOT-C", new DateOnly(2026, 1, 31), 30m);
        var recalled = await AddLotAsync(world, "LOT-D", new DateOnly(2026, 12, 31), 30m);

        var recalledLot = await _fixture.DbContext.StockLots.FirstAsync(l => l.Id == recalled);
        recalledLot.BlockForRecall();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var lots = await Gateway().GetEligibleLotsAsync(
            world.ItemId, world.WarehouseId, new DateOnly(2026, 6, 1), CancellationToken.None);

        Assert.Equal([world.LotId, later], lots.Select(l => l.StockLotId));
        Assert.DoesNotContain(expired, lots.Select(l => l.StockLotId));
        Assert.DoesNotContain(recalled, lots.Select(l => l.StockLotId));
    }

    // ---- Fixture -----------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId, Guid ConceptId, Guid ProductId, Guid ItemId, Guid WarehouseId, Guid LocationId, Guid LotId);

    private async Task VerifyAsync(World world)
    {
        var result = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> AddLotAsync(World world, string lotNumber, DateOnly expiry, decimal quantity)
    {
        var lot = StockLot.Create(world.ItemId, lotNumber, expiry);
        _fixture.DbContext.StockLots.Add(lot);
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            world.ItemId, world.WarehouseId, null, lot.Id, StockStatus.Available, quantity));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return lot.Id;
    }

    private async Task<World> BuildWorldAsync(
        decimal onHandQuantity,
        decimal? requestedQuantity = null,
        bool isControlled = false,
        DateOnly? lotExpiry = null)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"),
            ContactInfo.Create("pharmacist@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(
            PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Medication review", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create(
            "AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: isControlled,
            controlledCategoryItemId: isControlled ? catalogs.ControlledCategoryId : null);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 20m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", lotExpiry ?? new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, onHandQuantity));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var pharmacyOrder = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg",
            MedicationRoute.Oral, new DateOnly(2026, 6, 1), _clock.UtcNow,
            concept.Id, requestedQuantity: requestedQuantity);
        pharmacyOrder.AssignToLocation(location.Id);
        _fixture.DbContext.PharmacyOrders.Add(pharmacyOrder);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(pharmacyOrder.Id, concept.Id, product.Id, item.Id, warehouse.Id, location.Id, lot.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
