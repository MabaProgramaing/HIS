using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-075 (spec §24, §8.1): when Inventory refuses a line the dispense is not final and not lost --
/// it sits in StockIssuePending with the reason and the attempt counted; "Retry issue" sends the
/// unissued lines again under the same keys, once; a second retry changes nothing; and the
/// reconciliation report catches a line whose issue is missing or of a different quantity.
/// </summary>
public class RetryStockIssueTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock, new PharmacyUnitConversionService(_fixture.DbContext),
            new LotSelectionService(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock),
            PharmacyTestData.Reservations(_fixture, _clock),
            PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    private RetryStockIssueCommandHandler RetryHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            PharmacyTestData.Reservations(_fixture, _clock), _currentUser, _clock);

    [Fact]
    public async Task Finalize_WhenInventoryRefusesALine_LeavesTheDispenseStockIssuePending_WithTheReason_AndTheOtherLineIssued()
    {
        // Two products of the same medication: A has stock, B has one box less than asked.
        var world = await BuildWorldAsync(boxesOfA: 5m, boxesOfB: 1m);
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId,
            [
                new DispenseLineInput(world.ProductA, 10m, world.LotA),
                new DispenseLineInput(world.ProductB, 20m, world.LotB),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var dispense = await _fixture.DbContext.Dispenses.AsNoTracking().SingleAsync(d => d.Id == result.Value);
        Assert.Equal(DispenseStatus.StockIssuePending, dispense.Status);
        Assert.StartsWith("Stock.InsufficientStock", dispense.StockCommitError);
        Assert.Equal(1, dispense.StockIssueAttemptCount);
        Assert.Equal(_clock.UtcNow, dispense.LastStockIssueAttemptAt);
        Assert.Null(dispense.FinalizedAt);

        var lines = await _fixture.DbContext.DispenseLines.AsNoTracking().Where(l => l.DispenseId == dispense.Id).ToListAsync();
        var lineA = lines.Single(l => l.MedicationProductId == world.ProductA);
        var lineB = lines.Single(l => l.MedicationProductId == world.ProductB);
        Assert.NotNull(lineA.InventoryTransactionId);
        Assert.Null(lineB.InventoryTransactionId);

        // Only what moved counts as dispensed; the order stays open for the rest.
        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        Assert.Equal(10m, order.DispensedQuantity);
        Assert.Equal(PharmacyOrderStatus.PartiallyDispensed, order.Status);
        Assert.Equal(4m, await Gateway().GetAvailableQuantityAsync(world.ItemA, world.WarehouseId, null, CancellationToken.None));
        Assert.Equal(1m, await Gateway().GetAvailableQuantityAsync(world.ItemB, world.WarehouseId, null, CancellationToken.None));
    }

    [Fact]
    public async Task Retry_IssuesTheUnissuedLineOnce_UnderTheSameKey_AndASecondRetryIsANoOp()
    {
        var world = await BuildWorldAsync(boxesOfA: 5m, boxesOfB: 1m);
        await VerifyAsync(world);
        var pending = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId,
                [new DispenseLineInput(world.ProductA, 10m, world.LotA), new DispenseLineInput(world.ProductB, 20m, world.LotB)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // A retry while the shelf is still short: pending again, second attempt on record.
        _clock.UtcNow += TimeSpan.FromMinutes(5);
        var stillShort = await RetryHandler().Handle(new RetryStockIssueCommand(pending.Value), CancellationToken.None);
        Assert.True(stillShort.IsSuccess, stillShort.IsFailure ? stillShort.FirstError.Message : null);
        Assert.Equal(DispenseStatus.StockIssuePending, stillShort.Value.Status);
        Assert.Equal(2, stillShort.Value.StockIssueAttemptCount);
        _fixture.DbContext.ChangeTracker.Clear();

        // Stock arrives; the retry issues line B, and only line B, and the dispense is final.
        var shelfB = await _fixture.DbContext.StockBalances.SingleAsync(b => b.ItemId == world.ItemB && b.StockStatus == StockStatus.Available);
        shelfB.Adjust(4m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _clock.UtcNow += TimeSpan.FromMinutes(5);
        var retried = await RetryHandler().Handle(new RetryStockIssueCommand(pending.Value), CancellationToken.None);
        Assert.True(retried.IsSuccess, retried.IsFailure ? retried.FirstError.Message : null);
        Assert.Equal(DispenseStatus.Finalized, retried.Value.Status);
        Assert.Equal(3, retried.Value.StockIssueAttemptCount);
        Assert.Null(retried.Value.StockCommitError);
        Assert.All(retried.Value.Lines, l => Assert.NotNull(l.InventoryTransactionId));
        _fixture.DbContext.ChangeTracker.Clear();

        var issues = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.Type == InventoryTransactionType.Issue).ToListAsync();
        Assert.Equal(2, issues.Count);
        Assert.Equal(new[] { 1m, 2m }.OrderBy(q => q), issues.Select(i => i.Quantity).OrderBy(q => q));

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        Assert.Equal(30m, order.DispensedQuantity);
        Assert.Equal(PharmacyOrderStatus.Dispensed, order.Status);

        // A second retry on a finalized dispense: nothing moves, nothing is counted, same answer.
        var again = await RetryHandler().Handle(new RetryStockIssueCommand(pending.Value), CancellationToken.None);
        Assert.True(again.IsSuccess);
        Assert.Equal(DispenseStatus.Finalized, again.Value.Status);
        Assert.Equal(3, again.Value.StockIssueAttemptCount);
        Assert.Equal(2, await _fixture.DbContext.InventoryTransactions.AsNoTracking().CountAsync(t => t.Type == InventoryTransactionType.Issue));
        Assert.Equal(3m, await Gateway().GetAvailableQuantityAsync(world.ItemB, world.WarehouseId, null, CancellationToken.None));
    }

    // ---- Helpers (also used by the reconciliation tests below) ----------------------------------

    internal SqliteInMemoryFixture Fixture => _fixture;

    internal Task VerifyForReportAsync(World world) => VerifyAsync(world);

    /// <summary>Finalizes A (in stock) and B (short): a StockIssuePending dispense with one issued line.</summary>
    internal async Task<Guid> FinalizeForReportAsync(World world)
    {
        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId,
                [new DispenseLineInput(world.ProductA, 10m, world.LotA), new DispenseLineInput(world.ProductB, 20m, world.LotB)]),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        return result.Value;
    }

    internal sealed record World(
        Guid OrderId, Guid ConceptId, Guid ProductA, Guid ProductB, Guid ItemA, Guid ItemB, Guid WarehouseId, Guid LocationId, Guid LotA, Guid LotB);

    private async Task VerifyAsync(World world)
    {
        var handler = new VerifyPharmacyOrderCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));
        var result = await handler.Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>One medication, two products (A and B) on two items stocked in boxes of ten; an order for 30 tablets.</summary>
    internal async Task<World> BuildWorldAsync(decimal boxesOfA, decimal boxesOfB)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;
        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Visit", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        db.Encounters.Add(encounter);
        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var box = UnitOfMeasure.Create("BOX", "Box");
        var tablet = UnitOfMeasure.Create("TAB", "Tablet");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.AddRange(box, tablet);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);
        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);
        var itemA = Item.Create("DRUG-A", "Amoxil (box of 10)", category.Id, box.Id, type: ItemType.Drug);
        var itemB = Item.Create("DRUG-B", "Amoxicillin generic (box of 10)", category.Id, box.Id, type: ItemType.Drug);
        db.Items.AddRange(itemA, itemB);
        await db.SaveChangesAsync();

        var productA = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", itemA.Id, 10m, packageUnitOfMeasureId: box.Id, dispensingUnitOfMeasureId: tablet.Id, isPreferred: true);
        var productB = MedicationProduct.Create(concept.Id, "AMOX-B", "Amoxicillin generic", itemB.Id, 10m, packageUnitOfMeasureId: box.Id, dispensingUnitOfMeasureId: tablet.Id);
        db.MedicationProducts.AddRange(productA, productB);
        var lotA = StockLot.Create(itemA.Id, "LOT-A", new DateOnly(2027, 6, 30));
        var lotB = StockLot.Create(itemB.Id, "LOT-B", new DateOnly(2027, 6, 30));
        db.StockLots.AddRange(lotA, lotB);
        await db.SaveChangesAsync();
        db.StockBalances.Add(StockBalance.Create(itemA.Id, warehouse.Id, null, lotA.Id, StockStatus.Available, boxesOfA));
        db.StockBalances.Add(StockBalance.Create(itemB.Id, warehouse.Id, null, lotB.Id, StockStatus.Available, boxesOfB));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS", new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();
        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id, requestedQuantity: 30m);
        order.AssignToLocation(location.Id);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(order.Id, concept.Id, productA.Id, productB.Id, itemA.Id, itemB.Id, warehouse.Id, location.Id, lotA.Id, lotB.Id);
    }

    public void Dispose() => _fixture.Dispose();
}

/// <summary>HIS-075 (spec §8.1): the report lists a line whose Inventory issue is missing or of a different quantity, and nothing else.</summary>
public class DispenseIssueReconciliationTests : IDisposable
{
    private readonly RetryStockIssueTests _world = new();

    [Fact]
    public async Task Report_ListsTheMissingIssue_AndTheMismatch_AndSkipsTheClean()
    {
        var fixture = _world.Fixture;
        var world = await _world.BuildWorldAsync(boxesOfA: 5m, boxesOfB: 1m);
        await _world.VerifyForReportAsync(world);
        var pending = await _world.FinalizeForReportAsync(world);
        fixture.DbContext.ChangeTracker.Clear();

        // Line B has no issue (pending). Tamper with line A's issue quantity to fake a mismatch.
        var lineA = await fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == pending && l.MedicationProductId == world.ProductA);
        var issueA = await fixture.DbContext.InventoryTransactions.SingleAsync(t => t.Id == lineA.InventoryTransactionId);
        fixture.DbContext.Entry(issueA).Property("Quantity").CurrentValue = 3m;
        await fixture.DbContext.SaveChangesAsync();
        fixture.DbContext.ChangeTracker.Clear();

        var handler = new DispenseIssueReconciliationQueryHandler(fixture.DbContext);
        var result = await handler.Handle(new DispenseIssueReconciliationQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        var missing = Assert.Single(result.Value, r => r.Kind == DispenseIssueDiscrepancyKind.MissingIssue);
        Assert.Equal(world.ProductB, missing.MedicationProductId);
        Assert.Equal(DispenseStatus.StockIssuePending, missing.DispenseStatus);
        Assert.Null(missing.IssuedQuantity);
        var mismatch = Assert.Single(result.Value, r => r.Kind == DispenseIssueDiscrepancyKind.QuantityMismatch);
        Assert.Equal(world.ProductA, mismatch.MedicationProductId);
        Assert.Equal(1m, mismatch.DispensedStockQuantity);
        Assert.Equal(3m, mismatch.IssuedQuantity);
        Assert.Equal("Test Patient", mismatch.PatientName);

        // Restore the ledger row and the mismatch is gone; the pending line remains.
        var issueAgain = await fixture.DbContext.InventoryTransactions.SingleAsync(t => t.Id == lineA.InventoryTransactionId);
        fixture.DbContext.Entry(issueAgain).Property("Quantity").CurrentValue = 1m;
        await fixture.DbContext.SaveChangesAsync();
        fixture.DbContext.ChangeTracker.Clear();
        // CreatedAt is stamped by the audit interceptor with the real clock, so the window is today's.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var clean = await handler.Handle(new DispenseIssueReconciliationQuery(From: today.AddDays(-1), To: today.AddDays(1), PharmacyLocationId: world.LocationId), CancellationToken.None);
        Assert.Equal(DispenseIssueDiscrepancyKind.MissingIssue, Assert.Single(clean.Value).Kind);

        // Outside the window: nothing.
        var elsewhere = await handler.Handle(new DispenseIssueReconciliationQuery(From: today.AddDays(30)), CancellationToken.None);
        Assert.Empty(elsewhere.Value);
    }

    public void Dispose() => _world.Dispose();
}
