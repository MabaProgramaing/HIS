using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Destruction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The witness rule and the batch arithmetic (spec §28; HIS-124), as pure functions and on the
/// entity — so they hold however the aggregate is reached.
/// </summary>
public class DestructionWitnessRuleTests
{
    private static readonly DateTimeOffset At = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static DestructionBatch Batch() =>
        DestructionBatch.Open("DEST-0001", Guid.NewGuid(), DisposalMethod.Incineration, At, Guid.NewGuid());

    [Fact]
    public void AHighAlertOrHazardousMedicine_AlwaysNeedsAWitness_WhateverItIsWorth()
    {
        Assert.True(DestructionWitnessPolicy.IsWitnessRequired(anyHighAlert: true, anyHazardous: false, 0m, 500m));
        Assert.True(DestructionWitnessPolicy.IsWitnessRequired(anyHighAlert: false, anyHazardous: true, 0m, 500m));
    }

    [Fact]
    public void OrdinaryStockNeedsAWitnessOnlyAboveTheValueThreshold()
    {
        // A rule that makes a pharmacist find a colleague for four expired paracetamol is one people
        // work around, and a witness rule people work around protects nothing.
        Assert.False(DestructionWitnessPolicy.IsWitnessRequired(false, false, 12m, 500m));
        Assert.True(DestructionWitnessPolicy.IsWitnessRequired(false, false, 500m, 500m));
        Assert.True(DestructionWitnessPolicy.IsWitnessRequired(false, false, 900m, 500m));
    }

    [Fact]
    public void AWitnessCannotBeThePersonAuthorising()
    {
        var batch = Batch();
        batch.AddLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5m, DisposalReason.Expired);

        var pharmacist = Guid.NewGuid();

        // A signature from the same person twice is not a second pair of eyes, which is the entire
        // point of the rule. Same guarantee the controlled chain enforces (HIS-090).
        var ex = Assert.Throws<ArgumentException>(() =>
            batch.Authorise(At, pharmacist, pharmacist, witnessRequired: true));

        Assert.Contains("someone other than", ex.Message);
    }

    [Fact]
    public void WherePolicyDemandsAWitness_AuthorisingWithoutOneIsRefused()
    {
        var batch = Batch();
        batch.AddLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5m, DisposalReason.Expired);

        Assert.Throws<ArgumentException>(() => batch.Authorise(At, Guid.NewGuid(), null, witnessRequired: true));

        // And where it does not, no witness is fine: the rule is policy, not ceremony.
        var ordinary = Batch();
        ordinary.AddLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5m, DisposalReason.Expired);
        ordinary.Authorise(At, Guid.NewGuid(), null, witnessRequired: false);

        Assert.Equal(DestructionBatchStatus.Authorised, ordinary.Status);
    }

    [Fact]
    public void AnEmptyBatchHasNothingToDestroy()
    {
        Assert.Throws<InvalidOperationException>(() => Batch().Authorise(At, Guid.NewGuid(), null, false));
    }

    [Fact]
    public void TheBatchTotalsItsLines_AndTheReasonIsPerLine()
    {
        var batch = Batch();

        batch.AddLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, DisposalReason.Expired);
        batch.AddLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2.5m, DisposalReason.Damaged);
        batch.AddLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 7m, DisposalReason.TemperatureExcursion);

        Assert.Equal(19.5m, batch.TotalQuantity);
        Assert.Equal(3, batch.LineCount);

        // One trolley holds expired stock, damaged stock and a fridge failure's worth of vaccine.
        // A report that called them all "expired" would be one nobody can act on.
        Assert.Equal(3, batch.Lines.Select(l => l.Reason).Distinct().Count());
    }

    [Fact]
    public void ABatchCannotBeDestroyedUntilEveryLinesDisposalIsPosted()
    {
        var batch = Batch();
        var line = batch.AddLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5m, DisposalReason.Expired);
        batch.Authorise(At, Guid.NewGuid(), null, witnessRequired: false);

        // The stock has not left yet, so the batch is not destroyed.
        Assert.Throws<InvalidOperationException>(() => batch.MarkDestroyed(At, Guid.NewGuid()));

        line.RecordDisposal(Guid.NewGuid(), Guid.NewGuid());
        batch.MarkDestroyed(At, Guid.NewGuid());

        Assert.Equal(DestructionBatchStatus.Destroyed, batch.Status);

        // And a destroyed batch cannot be cancelled: the stock is gone.
        Assert.Throws<InvalidOperationException>(() => batch.Cancel());
    }

    [Fact]
    public void ALinesSourceKeyIsStable_BecauseADisposalHasNoReversingEntry()
    {
        var batch = Batch();
        var line = batch.AddLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5m, DisposalReason.Expired);

        // The same key every time it is asked for: it is the only thing standing between a retry
        // and a second write-off of stock nobody destroyed twice.
        Assert.Equal(line.SourceKey, line.SourceKey);
        Assert.Contains(batch.Id.ToString("N"), line.SourceKey);
        Assert.Contains(line.Id.ToString("N"), line.SourceKey);
    }
}

/// <summary>
/// The destruction batch against a real ledger (spec §28; HIS-124): the movement actually posted,
/// the controlled chain kept separate, and the waste report.
/// </summary>
public class DestructionBatchTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() =>
        new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private OpenDestructionBatchCommandHandler Open() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock, _fixture.DocumentNumberGenerator);

    private AddDestructionLineCommandHandler AddLine() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private AuthoriseDestructionBatchCommandHandler Authorise() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private DestroyBatchCommandHandler Destroy() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock, Gateway());

    private WasteReportQueryHandler WasteReport() => new(_fixture.DbContext, _clock);

    [Fact]
    public async Task DestroyingABatch_PostsTheDisposal_AndTheStockActuallyLeaves()
    {
        var world = await BuildAsync();

        var batchId = await OpenBatchAsync(world);
        await AddLineAsync(batchId, world.ProductId, 30m, DisposalReason.Expired, world.LotId);

        var authorised = await Authorise().Handle(
            new AuthoriseDestructionBatchCommand(batchId), CancellationToken.None);
        Assert.True(authorised.IsSuccess, authorised.IsFailure ? authorised.FirstError.Message : null);

        var before = await AvailableAsync(world);

        var destroyed = await Destroy().Handle(new DestroyBatchCommand(batchId), CancellationToken.None);
        Assert.True(destroyed.IsSuccess, destroyed.IsFailure ? destroyed.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();

        // The whole point of the task: the stock is actually gone from the ledger, not merely
        // recorded as destroyed in a pharmacy table.
        Assert.Equal(before - 30m, await AvailableAsync(world));

        var line = await _fixture.DbContext.DestructionBatchLines.AsNoTracking().SingleAsync();
        Assert.NotNull(line.InventoryTransactionId);
        Assert.NotNull(line.DisposalRequestId);

        var movement = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .SingleAsync(t => t.Id == line.InventoryTransactionId);

        Assert.Equal(InventoryTransactionType.DisposalOut, movement.Type);
        Assert.Equal(30m, movement.Quantity);
        Assert.Equal("DISPOSAL_EXPIRED", movement.ReasonCode);

        // Inventory keeps its own record, so its disposal report and the pharmacy's agree.
        var disposal = await _fixture.DbContext.DisposalRequests.AsNoTracking().SingleAsync();
        Assert.Equal(DisposalRequestStatus.Disposed, disposal.Status);
        Assert.Equal(movement.Id, disposal.PostedTransactionId);
    }

    [Fact]
    public async Task DestroyingTwice_PostsOneMovement_BecauseAWriteOffCannotBeUndone()
    {
        var world = await BuildAsync();

        var batchId = await OpenBatchAsync(world);
        await AddLineAsync(batchId, world.ProductId, 10m, DisposalReason.Damaged, world.LotId);
        await Authorise().Handle(new AuthoriseDestructionBatchCommand(batchId), CancellationToken.None);

        await Destroy().Handle(new DestroyBatchCommand(batchId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var after = await AvailableAsync(world);

        // The batch is already Destroyed, so a second call is refused outright -- and even if it
        // were not, the gateway is idempotent on the line's stable source key.
        var again = await Destroy().Handle(new DestroyBatchCommand(batchId), CancellationToken.None);
        Assert.True(again.IsFailure);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(after, await AvailableAsync(world));

        Assert.Equal(1, await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .CountAsync(t => t.Type == InventoryTransactionType.DisposalOut));
    }

    [Fact]
    public async Task AControlledMedication_IsRefusedHere_BecauseItHasItsOwnChain()
    {
        var world = await BuildAsync();
        var batchId = await OpenBatchAsync(world);

        var refused = await AddLine().Handle(
            new AddDestructionLineCommand(batchId, world.ControlledProductId, 5m, DisposalReason.Expired),
            CancellationToken.None);

        // HIS-090's chain records a collection witness, a destruction store and a register entry.
        // Letting controlled stock through here would give it a second, weaker path.
        Assert.True(refused.IsFailure);
        Assert.Equal("Destruction.ControlledNotAllowed", refused.FirstError.Code);
    }

    [Fact]
    public async Task DestroyingMoreThanIsThere_IsRefused_RatherThanQuietlyDestroyingWhatIsLeft()
    {
        var world = await BuildAsync();

        var batchId = await OpenBatchAsync(world);
        await AddLineAsync(batchId, world.ProductId, 5_000m, DisposalReason.Expired, world.LotId);
        await Authorise().Handle(new AuthoriseDestructionBatchCommand(batchId), CancellationToken.None);

        var destroyed = await Destroy().Handle(new DestroyBatchCommand(batchId), CancellationToken.None);

        // Clamping would leave the certificate and the ledger disagreeing about what was burned.
        Assert.True(destroyed.IsFailure);
        Assert.Equal("Stock.NothingToDispose", destroyed.FirstError.Code);
    }

    [Fact]
    public async Task TheWasteReport_GroupsByReason_AndCountsControlledSeparately()
    {
        var world = await BuildAsync();

        var batchId = await OpenBatchAsync(world);
        await AddLineAsync(batchId, world.ProductId, 20m, DisposalReason.Expired, world.LotId);
        await AddLineAsync(batchId, world.SecondProductId, 6m, DisposalReason.TemperatureExcursion, null);
        await Authorise().Handle(new AuthoriseDestructionBatchCommand(batchId), CancellationToken.None);
        await Destroy().Handle(new DestroyBatchCommand(batchId), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var report = await WasteReport().Handle(
            new WasteReportQuery(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30)), CancellationToken.None);

        Assert.True(report.IsSuccess, report.IsFailure ? report.FirstError.Message : null);
        Assert.Equal(26m, report.Value.TotalQuantityDestroyed);
        Assert.Equal(1, report.Value.BatchesDestroyed);

        var expired = Assert.Single(report.Value.ByReason, r => r.Reason == DisposalReason.Expired);
        Assert.Equal(20m, expired.Quantity);

        var excursion = Assert.Single(report.Value.ByReason, r => r.Reason == DisposalReason.TemperatureExcursion);
        Assert.Equal(6m, excursion.Quantity);

        // Controlled destruction is counted beside, never folded in: the two are destroyed under
        // different rules and reported to different people.
        Assert.Equal(0, report.Value.ControlledDestructions);
        Assert.Equal(0m, report.Value.ControlledQuantityDestroyed);
    }

    [Fact]
    public async Task ABatchOutsideThePeriod_IsNotOnTheReport()
    {
        var world = await BuildAsync();

        var batchId = await OpenBatchAsync(world);
        await AddLineAsync(batchId, world.ProductId, 20m, DisposalReason.Expired, world.LotId);
        await Authorise().Handle(new AuthoriseDestructionBatchCommand(batchId), CancellationToken.None);
        await Destroy().Handle(new DestroyBatchCommand(batchId), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var may = await WasteReport().Handle(
            new WasteReportQuery(new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 31)), CancellationToken.None);

        Assert.Equal(0m, may.Value.TotalQuantityDestroyed);
        Assert.Empty(may.Value.ByReason);
    }

    // ---- The world -------------------------------------------------------------------------------

    private sealed record World(
        Guid LocationId, Guid WarehouseId, Guid ItemId, Guid ProductId, Guid SecondProductId,
        Guid ControlledProductId, Guid LotId, Guid PharmacistId, Guid WitnessId);

    private async Task<Guid> OpenBatchAsync(World world)
    {
        var opened = await Open().Handle(
            new OpenDestructionBatchCommand(world.LocationId), CancellationToken.None);

        Assert.True(opened.IsSuccess, opened.IsFailure ? opened.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return opened.Value;
    }

    private async Task AddLineAsync(Guid batchId, Guid productId, decimal quantity, DisposalReason reason, Guid? lotId)
    {
        var added = await AddLine().Handle(
            new AddDestructionLineCommand(batchId, productId, quantity, reason, lotId), CancellationToken.None);

        Assert.True(added.IsSuccess, added.IsFailure ? added.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<decimal> AvailableAsync(World world) =>
        await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == world.ItemId && b.WarehouseId == world.WarehouseId
                        && b.StockStatus == StockStatus.Available)
            .SumAsync(b => (decimal?)b.QuantityOnHand) ?? 0m;

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));

        var witness = AppUser.Create(
            "witness", "hash", PersonName.Create("Wil", "Ness"), ContactInfo.Create("witness@example.test"));

        db.AppUsers.AddRange(pharmacist, witness);
        _currentUser.UserId = pharmacist.Id;

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("IPD", "Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("PARA-500", "Paracetamol", catalogs.DoseFormId, catalogs.RouteId);

        var controlledConcept = MedicationConcept.Create(
            "MORPH-10", "Morphine", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId);

        db.MedicationConcepts.AddRange(concept, controlledConcept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-1");
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "PARA-P", "Panadol", item.Id, 1m);
        var second = MedicationProduct.Create(concept.Id, "PARA-G", "Paracetamol (generic)", item.Id, 1m);
        var controlled = MedicationProduct.Create(controlledConcept.Id, "MORPH-P", "Morphine", item.Id, 1m);
        db.MedicationProducts.AddRange(product, second, controlled);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2026, 5, 31));
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();

        db.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 500m));

        // A second balance with no lot, for the line that does not name one.
        db.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, null, StockStatus.Available, 100m));

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            location.Id, warehouse.Id, item.Id, product.Id, second.Id, controlled.Id, lot.Id,
            pharmacist.Id, witness.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
