using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.FloorStock;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-078 (spec §38): a ward's floor stock is a real Inventory location, not a hidden quantity. A
/// par-level run tops the trolley back up to par, a consumption-based run replaces what was used,
/// both respect the ward's ceiling, and every top-up leaves as a lot-explicit FEFO transfer. A
/// delivery carrying controlled stock cannot be signed for alone, and the controlled lines reach the
/// register as IssueToWard when it is.
/// </summary>
public class FloorStockTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() =>
        new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private SaveFloorStockListCommandHandler SaveHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private FloorStockStatusQueryHandler StatusHandler() => new(_fixture.DbContext, _clock);

    private RunFloorStockReplenishmentCommandHandler RunHandler() =>
        new(_fixture.DbContext, Gateway(), _fixture.UnitOfWork, _currentUser, _clock);

    private ConfirmFloorStockReceiptCommandHandler ReceiptHandler() =>
        new(
            _fixture.DbContext,
            new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.UnitOfWork,
            _currentUser,
            _clock);

    [Fact]
    public async Task AParLevelRun_TopsTheWardBackUpToPar_FromTheSoonestExpiringLotFirst()
    {
        var world = await BuildWorldAsync();

        // Par 50, ward holds 20 -> ask for 30. The pharmacy has 10 of the June lot and plenty of the
        // December one, so FEFO splits the line: 10 from June, 20 from December.
        var result = await RunHandler().Handle(
            new RunFloorStockReplenishmentCommand(world.ListId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var run = await _fixture.DbContext.FloorStockReplenishments.AsNoTracking()
            .Include(r => r.Lines)
            .SingleAsync(r => r.Id == result.Value);

        Assert.Equal(FloorStockReplenishmentMethod.ParLevel, run.Method);
        Assert.Equal(30m, run.TotalRequestedQuantity);

        var lines = run.Lines.OrderBy(l => l.ExpiryDate).ToList();

        Assert.Equal(2, lines.Count);
        Assert.Equal(world.SoonLotId, lines[0].StockLotId);
        Assert.Equal(10m, lines[0].RequestedQuantity);
        Assert.Equal(world.LaterLotId, lines[1].StockLotId);
        Assert.Equal(20m, lines[1].RequestedQuantity);
        Assert.All(lines, line => Assert.Equal(20m, line.OnHandQuantity));

        var transfer = await _fixture.DbContext.StockTransfers.AsNoTracking()
            .Include(t => t.Lines)
            .SingleAsync(t => t.Id == run.StockTransferId);

        Assert.Equal(world.PharmacyWarehouseId, transfer.SourceWarehouseId);
        Assert.Equal(world.WardWarehouseId, transfer.DestinationWarehouseId);
        Assert.Equal(StockTransferStatus.Approved, transfer.Status);
        Assert.Equal(2, transfer.Lines.Count);
        Assert.All(transfer.Lines, line => Assert.NotNull(line.StockLotId));
    }

    [Fact]
    public async Task AConsumptionRun_SendsWhatTheWardUsed_NotWhatParWouldAskFor()
    {
        var world = await BuildWorldAsync(method: FloorStockReplenishmentMethod.ConsumptionBased, wardIssued: 12m);

        var result = await RunHandler().Handle(
            new RunFloorStockReplenishmentCommand(world.ListId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var run = await _fixture.DbContext.FloorStockReplenishments.AsNoTracking()
            .Include(r => r.Lines)
            .SingleAsync(r => r.Id == result.Value);

        // Used 12, so 12 goes back -- not the 30 a par top-up would have sent.
        Assert.Equal(12m, run.TotalRequestedQuantity);
        Assert.All(run.Lines, line => Assert.Equal(12m, line.ConsumedQuantity));
    }

    [Fact]
    public async Task AWardAtPar_IsSentNothing()
    {
        var world = await BuildWorldAsync(wardOnHand: 50m);

        var result = await RunHandler().Handle(
            new RunFloorStockReplenishmentCommand(world.ListId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FloorStock.NothingToSend", result.FirstError.Code);
        Assert.Empty(await _fixture.DbContext.StockTransfers.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task ATopUp_NeverPushesTheWardPastItsCeiling()
    {
        // Par 50, max 55, ward holds 20 and used 40: consumption would send 40, the ceiling allows 35.
        var world = await BuildWorldAsync(
            method: FloorStockReplenishmentMethod.ConsumptionBased, maxQuantity: 55m, wardIssued: 40m);

        var result = await RunHandler().Handle(
            new RunFloorStockReplenishmentCommand(world.ListId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var run = await _fixture.DbContext.FloorStockReplenishments.AsNoTracking()
            .Include(r => r.Lines)
            .SingleAsync(r => r.Id == result.Value);

        Assert.Equal(35m, run.TotalRequestedQuantity);
    }

    [Fact]
    public async Task AControlledDelivery_CannotBeSignedForAlone_AndReachesTheRegisterWhenItIs()
    {
        var world = await BuildWorldAsync(isControlled: true);

        var run = await RunHandler().Handle(new RunFloorStockReplenishmentCommand(world.ListId), CancellationToken.None);
        Assert.True(run.IsSuccess, run.IsFailure ? run.FirstError.Message : null);

        var unwitnessed = await ReceiptHandler().Handle(
            new ConfirmFloorStockReceiptCommand(run.Value), CancellationToken.None);

        Assert.True(unwitnessed.IsFailure);
        Assert.Equal("FloorStock.WitnessRequired", unwitnessed.FirstError.Code);

        var selfWitnessed = await ReceiptHandler().Handle(
            new ConfirmFloorStockReceiptCommand(run.Value, _currentUser.UserId), CancellationToken.None);

        Assert.True(selfWitnessed.IsFailure);

        var witnessed = await ReceiptHandler().Handle(
            new ConfirmFloorStockReceiptCommand(run.Value, world.WitnessUserId, "Counted into the CD cupboard."),
            CancellationToken.None);

        Assert.True(witnessed.IsSuccess, witnessed.IsFailure ? witnessed.FirstError.Message : null);

        var received = await _fixture.DbContext.FloorStockReplenishments.AsNoTracking().SingleAsync();

        Assert.Equal(FloorStockReplenishmentStatus.Received, received.Status);
        Assert.Equal(_currentUser.UserId, received.ReceivedByUserId);
        Assert.Equal(world.WitnessUserId, received.WitnessUserId);

        var entries = await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking().ToListAsync();

        Assert.NotEmpty(entries);
        Assert.All(entries, e => Assert.Equal(ControlledRegisterEntryType.IssueToWard, e.EntryType));
        Assert.All(entries, e => Assert.Equal(world.WitnessUserId, e.WitnessUserId));
        Assert.Equal(30m, entries.Sum(e => e.Quantity));
    }

    [Fact]
    public async Task AnUncontrolledDelivery_NeedsNoWitness_AndPostsNoRegisterEntry()
    {
        var world = await BuildWorldAsync();

        var run = await RunHandler().Handle(new RunFloorStockReplenishmentCommand(world.ListId), CancellationToken.None);

        var receipt = await ReceiptHandler().Handle(
            new ConfirmFloorStockReceiptCommand(run.Value), CancellationToken.None);

        Assert.True(receipt.IsSuccess, receipt.IsFailure ? receipt.FirstError.Message : null);
        Assert.Empty(await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Status_ReadsTheWardsOwnBalances_AndShowsTheVarianceAgainstPar()
    {
        var world = await BuildWorldAsync();

        var result = await StatusHandler().Handle(new FloorStockStatusQuery(world.ListId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var line = Assert.Single(result.Value.Lines);

        Assert.Equal(20m, line.OnHandQuantity);
        Assert.Equal(50m, line.ParQuantity);
        Assert.Equal(-30m, line.VarianceToPar);
        Assert.True(line.IsBelowPar);
        Assert.Equal(30m, line.SuggestedQuantity);
        Assert.Equal(new DateOnly(2026, 8, 31), line.EarliestExpiry);
    }

    [Fact]
    public async Task SavingAList_TakesTheWitnessRuleFromTheCatalogue_AndDropsWhatIsNoLongerApproved()
    {
        var world = await BuildWorldAsync(isControlled: true);

        var list = await _fixture.DbContext.FloorStockLists.AsNoTracking().Include(l => l.Lines).SingleAsync();

        Assert.True(list.RequiresWitnessOnReceipt);
        Assert.True(Assert.Single(list.Lines.Where(l => l.IsActive)).RequiresWitness);

        // Re-approve the list with no lines: the product stops being floor stock, the row stays.
        var result = await SaveHandler().Handle(
            new SaveFloorStockListCommand(
                list.Id, world.WardId, world.PharmacyLocationId, world.WardWarehouseId, null, null,
                FloorStockReplenishmentMethod.ParLevel, FloorStockList.DefaultConsumptionWindowDays, []),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var after = await _fixture.DbContext.FloorStockLists.AsNoTracking().Include(l => l.Lines).SingleAsync();

        Assert.Empty(after.Lines.Where(l => l.IsActive));
        Assert.Single(after.Lines);
        Assert.False(after.RequiresWitnessOnReceipt);
    }

    [Fact]
    public void ParAndConsumptionMath_RespectTheCeiling()
    {
        var line = FloorStockList
            .Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid())
            .AddLine(Guid.NewGuid(), Guid.NewGuid(), parQuantity: 50m, maxQuantity: 55m, requiresWitness: false);

        Assert.Equal(30m, line.ParTopUp(20m));
        Assert.Equal(0m, line.ParTopUp(50m));
        Assert.Equal(0m, line.ParTopUp(80m));

        Assert.Equal(12m, line.ConsumptionTopUp(20m, 12m));
        Assert.Equal(35m, line.ConsumptionTopUp(20m, 40m));
        Assert.Equal(0m, line.ConsumptionTopUp(20m, 0m));
        Assert.Equal(0m, line.ConsumptionTopUp(55m, 10m));
    }

    private sealed record World(
        Guid ListId,
        Guid WardId,
        Guid PharmacyLocationId,
        Guid PharmacyWarehouseId,
        Guid WardWarehouseId,
        Guid ProductId,
        Guid ItemId,
        Guid SoonLotId,
        Guid LaterLotId,
        Guid WitnessUserId);

    /// <summary>
    /// One ward supplied by one pharmacy. The ward holds <paramref name="wardOnHand"/> of a product
    /// whose par is 50; the pharmacy holds 10 of a lot expiring in August and 200 of one expiring in
    /// December, so a FEFO fill has to split.
    /// </summary>
    private async Task<World> BuildWorldAsync(
        FloorStockReplenishmentMethod method = FloorStockReplenishmentMethod.ParLevel,
        decimal wardOnHand = 20m,
        decimal maxQuantity = 200m,
        decimal wardIssued = 0m,
        bool isControlled = false)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var nurse = AppUser.Create("nurse", "hash", PersonName.Create("Nell", "Nurse"), ContactInfo.Create("nurse@example.test"));
        db.AppUsers.AddRange(pharmacist, nurse);
        await db.SaveChangesAsync();

        _currentUser.UserId = pharmacist.Id;

        var ward = Ward.Create("W1", "Medical ward");
        db.Wards.Add(ward);

        var pharmacyWarehouse = Warehouse.Create("PH-A", "Outpatient pharmacy");
        var wardWarehouse = Warehouse.Create("W1-STORE", "Medical ward store");
        db.Warehouses.AddRange(pharmacyWarehouse, wardWarehouse);

        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var tablet = UnitOfMeasure.Create("TAB", "Tablet");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(tablet);
        await db.SaveChangesAsync();

        var pharmacyLocation = PharmacyLocation.Create("LOC-A", "Outpatient", PharmacyServiceType.Outpatient, pharmacyWarehouse.Id);
        db.PharmacyLocations.Add(pharmacyLocation);

        var concept = MedicationConcept.Create("MORPH-10", "Morphine 10 mg", catalogs.DoseFormId, catalogs.RouteId);

        if (isControlled)
        {
            concept.Update(
                "Morphine 10 mg", null, catalogs.DoseFormId, catalogs.RouteId, "10 mg",
                null, null, null, null,
                isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId,
                isHighAlert: false, lasaGroupItemId: null,
                antimicrobialLevel: AntimicrobialRestrictionLevel.NotAntimicrobial, isHazardous: false,
                requiresRefrigeration: false, storageConditionItemId: null,
                isPediatricApplicable: false, isNeonatalApplicable: false, pregnancyCategoryItemId: null,
                requiresRenalAdjustment: false, requiresHepaticAdjustment: false, dosingNotes: null,
                medicationDefinitionId: null, standardCode: null, codingSystem: null,
                effectiveFrom: null, effectiveTo: null);
        }

        db.MedicationConcepts.Add(concept);

        var item = Item.Create("DRUG-1", "Morphine 10 mg", category.Id, tablet.Id, type: ItemType.Drug);
        db.Items.Add(item);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(
            concept.Id, "MORPH-A", "Morphine", item.Id, 1m, dispensingUnitOfMeasureId: tablet.Id, isPreferred: true);
        db.MedicationProducts.Add(product);

        var soonLot = StockLot.Create(item.Id, "LOT-AUG", new DateOnly(2026, 8, 31));
        var laterLot = StockLot.Create(item.Id, "LOT-DEC", new DateOnly(2026, 12, 31));
        db.StockLots.AddRange(soonLot, laterLot);
        await db.SaveChangesAsync();

        // The pharmacy's shelf: 10 of the August lot, 200 of December.
        db.StockBalances.Add(StockBalance.Create(item.Id, pharmacyWarehouse.Id, null, soonLot.Id, StockStatus.Available, 10m));
        db.StockBalances.Add(StockBalance.Create(item.Id, pharmacyWarehouse.Id, null, laterLot.Id, StockStatus.Available, 200m));

        // The ward's trolley.
        if (wardOnHand > 0)
            db.StockBalances.Add(StockBalance.Create(item.Id, wardWarehouse.Id, null, soonLot.Id, StockStatus.Available, wardOnHand));

        // What the ward used over the window, as Inventory issues out of the ward's own store.
        if (wardIssued > 0)
        {
            db.InventoryTransactions.Add(InventoryTransaction.Create(
                InventoryTransactionType.Issue, item.Id, wardWarehouse.Id, wardIssued,
                stockLotId: soonLot.Id, stockStatus: StockStatus.Available));
        }

        await db.SaveChangesAsync();

        var save = await SaveHandler().Handle(
            new SaveFloorStockListCommand(
                null, ward.Id, pharmacyLocation.Id, wardWarehouse.Id, null, nurse.Id,
                method, FloorStockList.DefaultConsumptionWindowDays,
                [new FloorStockLineInput(product.Id, 50m, maxQuantity)]),
            CancellationToken.None);

        Assert.True(save.IsSuccess, save.IsFailure ? save.FirstError.Message : null);

        db.ChangeTracker.Clear();

        return new World(
            save.Value, ward.Id, pharmacyLocation.Id, pharmacyWarehouse.Id, wardWarehouse.Id,
            product.Id, item.Id, soonLot.Id, laterLot.Id, nurse.Id);
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
