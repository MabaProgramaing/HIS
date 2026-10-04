using GreenLand.Application.Features.Pharmacy.Recalls;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>The recall closure rules on their own (spec §39; HIS-096).</summary>
public class RecallClosureRuleTests
{
    [Fact]
    public void WhatLeftAndHasNotComeBackIsWhatBlocksClosure()
    {
        // Six went out, four came back, one was destroyed: one is still somewhere.
        Assert.Equal(1m, RecallClosureRules.Unaccounted(6m, 4m, 1m, 0m));

        // "Not retrievable" accounts for a unit — the entity already refuses it without an explanation.
        Assert.Equal(0m, RecallClosureRules.Unaccounted(6m, 4m, 1m, 1m));

        // More accounted for than went out is not a negative balance; it is zero and a data question.
        Assert.Equal(0m, RecallClosureRules.Unaccounted(6m, 6m, 2m, 0m));
    }

    [Fact]
    public void ClosureNeedsBothAnEmptyWorklistAndAZeroBalance()
    {
        Assert.True(RecallClosureRules.CanClose(0, 0m));

        // A follow-up still open means somebody is mid-chase, whatever the arithmetic says.
        Assert.False(RecallClosureRules.CanClose(1, 0m));

        // And every row closed does not help if a ward kept two of the six it was sent.
        Assert.False(RecallClosureRules.CanClose(0, 2m));
    }

    [Fact]
    public void AShelfShortfallIsAQuestion_NotABar()
    {
        Assert.Equal(40m, RecallClosureRules.QuarantineShortfall(100m, 60m));
        Assert.Equal(0m, RecallClosureRules.QuarantineShortfall(100m, 100m));

        // Finding more than the recall said to block is not a negative shortfall.
        Assert.Equal(0m, RecallClosureRules.QuarantineShortfall(100m, 120m));
    }

    [Fact]
    public void APartialReturnIsRecordedAsWhatCameBack_NotAsAllOfIt()
    {
        var followUp = RecallFollowUp.ForFloorStock(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 6m, Guid.NewGuid());

        Assert.Equal(RecallExposureKind.FloorStock, followUp.ExposureKind);
        Assert.Equal(6m, followUp.UnaccountedQuantity);

        followUp.Record(
            RecallFollowUpStatus.Returned, Guid.NewGuid(), DateTimeOffset.UtcNow,
            null, "RET-2026-0001", null, retrievedQuantity: 4m);

        Assert.Equal(4m, followUp.RetrievedQuantity);

        // Closed, so it no longer reads as outstanding on the row — but the recall's balance still
        // counts the two that never came back, which is what refuses closure.
        Assert.Equal(0m, followUp.UnaccountedQuantity);
    }

    [Fact]
    public void ReturnedWithNoFigureMeansAllOfIt()
    {
        var followUp = RecallFollowUp.ForKit(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 3m, Guid.NewGuid(), null);

        followUp.Record(
            RecallFollowUpStatus.Destroyed, Guid.NewGuid(), DateTimeOffset.UtcNow, null, "CERT-1", null);

        // Saying nothing and meaning "some" is how a recall closes with stock still on a ward.
        Assert.Equal(3m, followUp.RetrievedQuantity);
    }

    [Fact]
    public void RetrievingMoreThanWentOutIsRefused()
    {
        var followUp = RecallFollowUp.ForKit(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 3m, null, null);

        Assert.Throws<ArgumentException>(() => followUp.Record(
            RecallFollowUpStatus.Returned, Guid.NewGuid(), DateTimeOffset.UtcNow, null, "RET-1", null, 4m));
    }

    [Fact]
    public void AcknowledgingIsProgress_NotClosure()
    {
        var followUp = RecallFollowUp.ForKit(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2m, Guid.NewGuid(), null);
        var nurse = Guid.NewGuid();
        var first = DateTimeOffset.UtcNow;

        followUp.Acknowledge(nurse, first);

        Assert.Equal(RecallFollowUpStatus.Acknowledged, followUp.Status);
        Assert.False(followUp.IsClosed);
        Assert.Equal(2m, followUp.UnaccountedQuantity);

        // Acknowledging twice does not rewrite who saw it first.
        followUp.Acknowledge(Guid.NewGuid(), first.AddHours(1));
        Assert.Equal(nurse, followUp.AcknowledgedByUserId);
        Assert.Equal(first, followUp.AcknowledgedAt);
    }

    [Fact]
    public void TheShelfQuantityAccumulatesAcrossSweeps()
    {
        var recall = ProductRecall.Create(
            _ => "REC-1", Guid.NewGuid(), RecallSource.Supplier, RecallClassification.ClassI,
            "Particulate matter", DateTimeOffset.UtcNow);

        var lotId = Guid.NewGuid();
        recall.Activate(null, DateTimeOffset.UtcNow);
        var lot = recall.RecordAffectedLot(lotId, "LOT-A", 100m);

        lot.RecordQuarantine(60m, Guid.NewGuid(), DateTimeOffset.UtcNow);
        lot.RecordQuarantine(20m, Guid.NewGuid(), DateTimeOffset.UtcNow);

        // A second sweep finds what the first missed rather than replacing the count.
        Assert.Equal(80m, lot.QuantityQuarantined);
        Assert.Equal(20m, RecallClosureRules.QuarantineShortfall(lot.QuantityBlocked, lot.QuantityQuarantined));
    }
}

/// <summary>Recall exposure beyond dispensing, and the closure it gates (spec §39; HIS-096).</summary>
public class RecallExposureTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private GenerateRecallFollowUpsCommandHandler Generate() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private RecordRecallFollowUpCommandHandler Record() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private GetRecallReconciliationQueryHandler Reconciliation() =>
        new(new RecallReconciliationReader(_fixture.DbContext));

    private CloseRecallCommandHandler Close() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    [Fact]
    public async Task TheChaseListCoversKitsAndFloorStock_NotOnlyDispenses()
    {
        var world = await BuildAsync();

        var generated = await Generate().Handle(new GenerateRecallFollowUpsCommand(world.RecallId), CancellationToken.None);

        Assert.True(generated.IsSuccess, generated.IsFailure ? generated.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
        var followUps = await _fixture.DbContext.RecallFollowUps.AsNoTracking().ToListAsync();

        // A sealed kit on a ward is the easiest exposure to miss and the easiest to retrieve.
        var kit = Assert.Single(followUps, f => f.ExposureKind == RecallExposureKind.Kit);
        Assert.Equal(world.KitId, kit.MedicationKitId);
        Assert.Equal(world.WardId, kit.WardId);
        Assert.Equal(2m, kit.Quantity);

        // Floor stock: nobody signed for it patient by patient, so the ward is the traceability.
        var floorStock = Assert.Single(followUps, f => f.ExposureKind == RecallExposureKind.FloorStock);
        Assert.Equal(world.WardId, floorStock.WardId);
        Assert.Equal(6m, floorStock.Quantity);
        Assert.Null(floorStock.PatientId);

        // Re-running finds nothing new rather than duplicating the work already done.
        var again = await Generate().Handle(new GenerateRecallFollowUpsCommand(world.RecallId), CancellationToken.None);
        Assert.Equal(0, again.Value);
    }

    [Fact]
    public async Task AKitComponentAlreadyUsedUp_IsNotChased()
    {
        var world = await BuildAsync(kitFullyUsed: true);

        await Generate().Handle(new GenerateRecallFollowUpsCommand(world.RecallId), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
        var followUps = await _fixture.DbContext.RecallFollowUps.AsNoTracking().ToListAsync();

        // Nothing left in the kit to retrieve; chasing it would be a row nobody can close.
        Assert.DoesNotContain(followUps, f => f.ExposureKind == RecallExposureKind.Kit);
    }

    [Fact]
    public async Task ARecallDoesNotCloseWhileAWardStillHoldsSomeOfIt()
    {
        var world = await BuildAsync();
        await Generate().Handle(new GenerateRecallFollowUpsCommand(world.RecallId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var refusedWhileOpen = await Close().Handle(new CloseRecallCommand(world.RecallId), CancellationToken.None);

        Assert.True(refusedWhileOpen.IsFailure);
        Assert.Equal("Recall.NotReconciled", refusedWhileOpen.FirstError.Code);

        // The ward returns four of the six it was sent and cannot find the other two.
        var floorStockId = await _fixture.DbContext.RecallFollowUps
            .Where(f => f.ExposureKind == RecallExposureKind.FloorStock).Select(f => f.Id).SingleAsync();

        var kitId = await _fixture.DbContext.RecallFollowUps
            .Where(f => f.ExposureKind == RecallExposureKind.Kit).Select(f => f.Id).SingleAsync();

        var partial = await Record().Handle(
            new RecordRecallFollowUpCommand(
                floorStockId, RecallFollowUpStatus.Returned, EvidenceReference: "RET-2026-0001", RetrievedQuantity: 4m),
            CancellationToken.None);

        Assert.True(partial.IsSuccess, partial.IsFailure ? partial.FirstError.Message : null);

        await Record().Handle(
            new RecordRecallFollowUpCommand(kitId, RecallFollowUpStatus.Returned, EvidenceReference: "RET-2026-0002"),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var balance = await Reconciliation().Handle(new GetRecallReconciliationQuery(world.RecallId), CancellationToken.None);

        Assert.Equal(8m, balance.Value.QuantityDistributed);
        Assert.Equal(6m, balance.Value.QuantityReturned);
        Assert.Equal(2m, balance.Value.QuantityUnaccounted);
        Assert.False(balance.Value.CanClose);

        // Every follow-up is closed and the recall still will not close: two units are on a ward.
        Assert.Equal(0, balance.Value.OpenFollowUps);

        var refusedForTheBalance = await Close().Handle(new CloseRecallCommand(world.RecallId, "Chased"), CancellationToken.None);

        Assert.True(refusedForTheBalance.IsFailure);
        Assert.Equal("Recall.NotReconciled", refusedForTheBalance.FirstError.Code);
        Assert.Contains("2", refusedForTheBalance.FirstError.Message);
    }

    [Fact]
    public async Task SayingWhereTheLastUnitsWent_LetsTheRecallClose()
    {
        var world = await BuildAsync();
        await Generate().Handle(new GenerateRecallFollowUpsCommand(world.RecallId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        foreach (var id in await _fixture.DbContext.RecallFollowUps.Select(f => f.Id).ToListAsync())
        {
            var recorded = await Record().Handle(
                new RecordRecallFollowUpCommand(
                    id, RecallFollowUpStatus.NotRetrievable, Notes: "Given to the patient before the notice arrived"),
                CancellationToken.None);

            Assert.True(recorded.IsSuccess, recorded.IsFailure ? recorded.FirstError.Message : null);
        }

        _fixture.DbContext.ChangeTracker.Clear();

        // The shelf shortfall is not a bar, but it has to be explained: 100 blocked, nothing swept.
        var unexplained = await Close().Handle(new CloseRecallCommand(world.RecallId), CancellationToken.None);

        Assert.True(unexplained.IsFailure);
        Assert.Equal("Recall.ShortfallUnexplained", unexplained.FirstError.Code);

        var closed = await Close().Handle(
            new CloseRecallCommand(world.RecallId, "The batch was fully issued before the notice arrived."),
            CancellationToken.None);

        Assert.True(closed.IsSuccess, closed.IsFailure ? closed.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
        var recall = await _fixture.DbContext.ProductRecalls.AsNoTracking().SingleAsync(r => r.Id == world.RecallId);

        Assert.Equal(ProductRecallStatus.Closed, recall.Status);
        Assert.Equal("The batch was fully issued before the notice arrived.", recall.ClosureNote);
    }

    [Fact]
    public async Task TheTraceabilityReportGroupsByWhereItWent_UnaccountedFirst()
    {
        var world = await BuildAsync();
        await Generate().Handle(new GenerateRecallFollowUpsCommand(world.RecallId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var kitId = await _fixture.DbContext.RecallFollowUps
            .Where(f => f.ExposureKind == RecallExposureKind.Kit).Select(f => f.Id).SingleAsync();

        await Record().Handle(
            new RecordRecallFollowUpCommand(kitId, RecallFollowUpStatus.Returned, EvidenceReference: "RET-1"),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var report = await new RecallTraceabilityQueryHandler(_fixture.DbContext, new DirectSender(_fixture.DbContext))
            .Handle(new RecallTraceabilityQuery(world.RecallId), CancellationToken.None);

        Assert.True(report.IsSuccess, report.IsFailure ? report.FirstError.Message : null);

        Assert.Equal(2, report.Value.Exposure.Count);

        // The report is read to find what is still out there, so that group comes first.
        var first = report.Value.Exposure[0];
        Assert.Equal(RecallExposureKind.FloorStock, first.ExposureKind);
        Assert.Equal(world.WardId, first.WardId);
        Assert.Equal(6m, first.Unaccounted);

        var kitGroup = report.Value.Exposure[1];
        Assert.Equal(RecallExposureKind.Kit, kitGroup.ExposureKind);
        Assert.Equal(0m, kitGroup.Unaccounted);
        Assert.Equal(2m, kitGroup.Retrieved);

        Assert.False(report.Value.Reconciliation.CanClose);
    }

    // ---- Fixture -----------------------------------------------------------------------------------

    /// <summary>The traceability report asks for the balance through the mediator; this is that one call.</summary>
    private sealed class DirectSender(GreenLand.Persistence.ApplicationDbContext dbContext) : MediatR.ISender
    {
        public async Task<TResponse> Send<TResponse>(
            MediatR.IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            var handled = await new GetRecallReconciliationQueryHandler(new RecallReconciliationReader(dbContext))
                .Handle((GetRecallReconciliationQuery)(object)request, cancellationToken);

            return (TResponse)(object)handled;
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : MediatR.IRequest =>
            throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
            MediatR.IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed record World(Guid RecallId, Guid WardId, Guid KitId, Guid LotId);

    private async Task<World> BuildAsync(bool kitFullyUsed = false)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        var ward = Ward.Create("WC", "Ward C");
        db.Wards.Add(ward);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("IPD", "Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-R1");
        var concept = MedicationConcept.Create("REC-1", "Recalled medicine", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "REC-1-P", "Recalled brand", item.Id, 1m);
        db.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-R", new DateOnly(2027, 6, 30));
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();

        // A kit on the ward still holding two of the recalled units.
        var template = MedicationKitTemplate.Create("CRASH", "Crash trolley", location.Id);
        db.MedicationKitTemplates.Add(template);
        await db.SaveChangesAsync();

        var kit = MedicationKit.Create(template.Id, "KIT-001", location.Id, ward.Id);
        var component = kit.AddComponent(
            product.Id, item.Id, 2m, lot.Id, "LOT-R", new DateOnly(2027, 6, 30), null, false);

        if (kitFullyUsed)
            component.RecordOutcome(2m, 0m);

        db.MedicationKits.Add(kit);
        db.MedicationKitComponents.Add(component);
        await db.SaveChangesAsync();

        // Six units sent to the ward as floor stock.
        var wardWarehouse = Warehouse.Create("WARD-C", "Ward C store");
        db.Warehouses.Add(wardWarehouse);
        await db.SaveChangesAsync();

        var list = FloorStockList.Create(ward.Id, location.Id, wardWarehouse.Id);
        db.FloorStockLists.Add(list);

        var transfer = StockTransfer.Create(_ => "TRF-0001", warehouse.Id, wardWarehouse.Id);
        db.StockTransfers.Add(transfer);
        await db.SaveChangesAsync();

        var replenishment = FloorStockReplenishment.Create(
            list.Id, ward.Id, location.Id, transfer.Id, "TRF-0001",
            FloorStockReplenishmentMethod.ParLevel, pharmacist.Id, _clock.UtcNow);

        var replenishmentLine = replenishment.AddLine(
            product.Id, item.Id, 0m, 6m, 6m, 6m, 6m, lot.Id, "LOT-R", new DateOnly(2027, 6, 30), false);

        db.FloorStockReplenishments.Add(replenishment);
        db.FloorStockReplenishmentLines.Add(replenishmentLine);
        await db.SaveChangesAsync();

        var recall = ProductRecall.Create(
            _ => "REC-0001", item.Id, RecallSource.Supplier, RecallClassification.ClassI,
            "Particulate matter found in the batch", _clock.UtcNow);

        recall.Activate(pharmacist.Id, _clock.UtcNow);
        recall.RecordAffectedLot(lot.Id, "LOT-R", 100m);

        db.ProductRecalls.Add(recall);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(recall.Id, ward.Id, kit.Id, lot.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
