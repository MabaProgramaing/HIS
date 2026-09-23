using System.Globalization;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.Integration;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events.Pharmacy;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Reversing a dispense as a correction (spec §28, HIS-056): the whole dispense is undone, stock
/// comes back through a paired ledger reversal on the same lot, the order reopens, Billing is
/// credited per line -- and every guard that would make the reversal a lie refuses it.
/// </summary>
public class DispenseReversalTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private ReverseDispenseCommandHandler Handler(PharmacyOptions? options = null) =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _currentUser, _clock, Options.Create(options ?? new PharmacyOptions()));

    [Fact]
    public async Task HappyPath_RestoresStockOnTheSameLot_ReopensTheOrder_AndCreditsEachLine()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);
        _clock.UtcNow += TimeSpan.FromHours(2);

        var result = await Handler().Handle(
            new ReverseDispenseCommand(world.DispenseId, "Wrong patient selected"), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        Assert.Equal(20m, result.Value.RestoredQuantity);
        Assert.Equal(0, result.Value.ControlledEntriesPosted);
        var line = Assert.Single(result.Value.Lines);

        _fixture.DbContext.ChangeTracker.Clear();

        // Back to the 100 the lot held before the dispense, on the same lot.
        var available = await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, world.LotId, CancellationToken.None);
        Assert.Equal(100m, available);

        var reversal = await _fixture.DbContext.InventoryTransactions.AsNoTracking().FirstAsync(t => t.Id == line.ReversalInventoryTransactionId);
        Assert.Equal(InventoryTransactionType.PositiveAdjustment, reversal.Type);
        Assert.Equal(line.IssueInventoryTransactionId, reversal.ReversalOfTransactionId);
        Assert.Equal(world.LotId, reversal.StockLotId);
        Assert.Equal("LOT-A", reversal.LotNumber);
        Assert.Equal(ReverseDispenseCommandHandler.ReasonCode, reversal.ReasonCode);

        var dispense = await _fixture.DbContext.Dispenses.AsNoTracking().FirstAsync(d => d.Id == world.DispenseId);
        Assert.Equal(DispenseStatus.Reversed, dispense.Status);
        Assert.Equal(_currentUser.UserId, dispense.ReversedByUserId);
        Assert.Equal("Wrong patient selected", dispense.ReversalReason);
        Assert.Equal(_clock.UtcNow, dispense.ReversedAt);
        Assert.Null(dispense.ReversalWitnessUserId);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync(o => o.Id == world.OrderId);
        Assert.Equal(0m, order.DispensedQuantity);
        Assert.Equal(30m, order.RemainingQuantity);

        // The read model tells the story the task asked for: reversed (correction) by whom, why.
        var read = await new GetDispenseQueryHandler(_fixture.DbContext).Handle(new GetDispenseQuery(world.DispenseId), CancellationToken.None);
        var dto = read.Value;
        Assert.Equal("Pat Pharm", dto.ReversedByName);
        Assert.Equal("Wrong patient selected", dto.ReversalReason);
    }

    [Fact]
    public async Task HappyPath_RaisesTheHeaderEventAndOneCreditPerLine_KeyedLikeTheCharge()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        // The fixture's save clears domain events after dispatching them, so catch them on the way
        // out: the same interceptor seam the outbox rides in production.
        var raised = new List<IDomainEvent>();
        _fixture.DbContext.SavingChanges += (_, _) => raised.AddRange(
            _fixture.DbContext.ChangeTracker.Entries<Dispense>().SelectMany(e => e.Entity.DomainEvents));

        var result = await Handler().Handle(
            new ReverseDispenseCommand(world.DispenseId, "Wrong product"), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var header = Assert.Single(raised.OfType<DispenseReversedDomainEvent>());
        Assert.Equal("Wrong product", header.Reason);
        Assert.Equal(_currentUser.UserId, header.ReversedByUserId);

        var credit = Assert.Single(raised.OfType<DispenseLineChargeReversedDomainEvent>());
        Assert.Equal(world.DispenseLineId, credit.DispenseLineId);
        Assert.Equal(20m, credit.Quantity);
        Assert.Equal(result.Value.Lines[0].ReversalInventoryTransactionId, credit.ReversalInventoryTransactionId);

        // And on the integration boundary the credit is keyed by the line, exactly as the charge was.
        // Nothing is staged in this fixture, so the publisher takes the fallback path and hands the
        // envelope from the shared table to IIntegrationEventPublisher (HIS-059).
        var publisher = new RecordingIntegrationEventPublisher();
        var outbox = new DomainEventOutboxPublisher(
            publisher, new OutboxStaging(), [new PharmacyEnvelopeSource()], new NoOpPublisher(), _fixture.DbContext,
            new FakeDateTimeProvider(), new FakeCorrelationContext(), _currentUser);
        await new DispenseReversedToOutboxHandler(outbox)
            .Handle(new DomainEventNotification<DispenseReversedDomainEvent>(header), CancellationToken.None);
        await new DispenseLineChargeReversedToOutboxHandler(outbox)
            .Handle(new DomainEventNotification<DispenseLineChargeReversedDomainEvent>(credit), CancellationToken.None);

        var headerEvent = Assert.Single(publisher.Published, e => e.EventType == PharmacyEventTypes.DispenseReversed);
        Assert.Equal(world.DispenseId, headerEvent.AggregateId);
        Assert.Equal("Wrong product", headerEvent.Payload["reason"]);

        var creditEvent = Assert.Single(publisher.Published, e => e.EventType == PharmacyEventTypes.DispenseLineChargeReversed);
        Assert.Equal("DispenseLine", creditEvent.AggregateType);
        Assert.Equal(world.DispenseLineId, creditEvent.AggregateId);
        Assert.Equal(20m, decimal.Parse(creditEvent.Payload["quantity"], CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Reversal_IsIdempotent_TheSecondCallIsRefusedAndStockMovesOnce()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        var first = await Handler().Handle(new ReverseDispenseCommand(world.DispenseId, "Wrong patient"), CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await Handler().Handle(new ReverseDispenseCommand(world.DispenseId, "Wrong patient"), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("Dispense.AlreadyReversed", second.FirstError.Code);

        var available = await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None);
        Assert.Equal(100m, available);
    }

    [Fact]
    public async Task Administered_IsRefused()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);
        _clock.UtcNow += TimeSpan.FromHours(1);

        var administration = MedicationAdministration.Create(world.PatientId, world.MedicationOrderId, "Amoxicillin", _clock.UtcNow);
        administration.RecordGiven(world.WitnessUserId, _clock.UtcNow);
        _fixture.DbContext.MedicationAdministrations.Add(administration);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(new ReverseDispenseCommand(world.DispenseId, "Wrong patient"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.Administered", result.FirstError.Code);

        var available = await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None);
        Assert.Equal(80m, available);
    }

    [Fact]
    public async Task WindowExpired_IsRefused_AndTheWindowIsConfigurable()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);
        _clock.UtcNow += TimeSpan.FromHours(25);

        var expired = await Handler().Handle(new ReverseDispenseCommand(world.DispenseId, "Wrong patient"), CancellationToken.None);

        Assert.True(expired.IsFailure);
        Assert.Equal("Dispense.ReversalWindowExpired", expired.FirstError.Code);

        var wider = await Handler(new PharmacyOptions { DispenseReversalWindowHours = 48 })
            .Handle(new ReverseDispenseCommand(world.DispenseId, "Wrong patient"), CancellationToken.None);

        Assert.True(wider.IsSuccess, wider.IsFailure ? wider.FirstError.Message : null);
    }

    [Fact]
    public async Task Controlled_WithoutAWitness_IsRefused_WithOne_PostsAWitnessedRegisterEntry()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m, controlled: true);

        var withoutWitness = await Handler().Handle(new ReverseDispenseCommand(world.DispenseId, "Wrong patient"), CancellationToken.None);

        Assert.True(withoutWitness.IsFailure);
        Assert.Equal("Dispense.WitnessRequired", withoutWitness.FirstError.Code);

        var selfWitnessed = await Handler().Handle(
            new ReverseDispenseCommand(world.DispenseId, "Wrong patient", _currentUser.UserId), CancellationToken.None);

        Assert.True(selfWitnessed.IsFailure);
        Assert.Equal("Dispense.WitnessRequired", selfWitnessed.FirstError.Code);

        var result = await Handler().Handle(
            new ReverseDispenseCommand(world.DispenseId, "Wrong patient", world.WitnessUserId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        Assert.Equal(1, result.Value.ControlledEntriesPosted);
        _fixture.DbContext.ChangeTracker.Clear();

        var entries = await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking()
            .Where(e => e.DispenseLineId == world.DispenseLineId)
            .ToListAsync();
        var issue = Assert.Single(entries, e => e.EntryType == ControlledRegisterEntryType.IssueToPatient);
        var back = Assert.Single(entries, e => e.EntryType == ControlledRegisterEntryType.ReturnReceived);
        Assert.Equal(world.WitnessUserId, back.WitnessUserId);
        Assert.Equal(issue.Id, back.ReversesEntryId);
        Assert.Equal(20m, back.Quantity);
        Assert.Equal(result.Value.Lines[0].ReversalInventoryTransactionId, back.InventoryTransactionId);
        Assert.Equal(0m, entries.Sum(e => e.SignedQuantity));

        var dispense = await _fixture.DbContext.Dispenses.AsNoTracking().FirstAsync(d => d.Id == world.DispenseId);
        Assert.Equal(world.WitnessUserId, dispense.ReversalWitnessUserId);
    }

    [Fact]
    public async Task Compounded_OrAlreadyPartlyReturned_IsRefused()
    {
        var world = await BuildDispensedWorldAsync(dispensedQuantity: 20m, requestedQuantity: 30m);

        var formula = CompoundingFormula.Create("F-AMOX", "Amoxicillin suspension", CompoundingType.NonSterile);
        _fixture.DbContext.CompoundingFormulas.Add(formula);
        var version = CompoundingFormulaVersion.CreateDraft(formula.Id, 1, "Mix and shake", 20m);
        _fixture.DbContext.CompoundingFormulaVersions.Add(version);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.CompoundingOrders.Add(CompoundingOrder.Create(
            "CMP-1", version.Id, world.LocationId, 20m, _currentUser.UserId!.Value, _clock.UtcNow,
            world.PatientId, world.EncounterId, world.OrderId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var compounded = await Handler().Handle(new ReverseDispenseCommand(world.DispenseId, "Wrong patient"), CancellationToken.None);

        Assert.True(compounded.IsFailure);
        Assert.Equal("Dispense.CompoundedNotReversible", compounded.FirstError.Code);
    }

    // ---- Fixture -----------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId,
        Guid MedicationOrderId,
        Guid DispenseId,
        Guid DispenseLineId,
        Guid ItemId,
        Guid WarehouseId,
        Guid LocationId,
        Guid LotId,
        Guid PatientId,
        Guid EncounterId,
        Guid WitnessUserId);

    /// <summary>
    /// A finalized dispense with its real ledger issue on a lot that held 100, mirroring
    /// <see cref="ReturnPipelineTests"/>; controlled medication also carries its register issue entry,
    /// because the reversal has to be able to name the entry it undoes.
    /// </summary>
    private async Task<World> BuildDispensedWorldAsync(decimal dispensedQuantity, decimal requestedQuantity, bool controlled = false)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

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

        var concept = controlled
            ? MedicationConcept.Create("MORPH-10", "Morphine 10 mg", catalogs.DoseFormId, catalogs.RouteId, isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId)
            : MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "PROD-A", "Product A", item.Id, 20m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var expiry = new DateOnly(2027, 1, 31);
        var lot = StockLot.Create(item.Id, "LOT-A", expiry);
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        // 100 on hand minus what the dispense already took off the shelf.
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 100m - dispensedQuantity));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, concept.GenericNameEn, "1", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, concept.GenericNameEn, MedicationRoute.Oral,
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

        // One lot, stated as one share (HIS-144): the register reads allocations now, and a line that
        // names a lot without them is refused at the save boundary.
        line.AllocateLots([new LotShare(lot.Id, dispensedQuantity, 1, "LOT-A", expiry)]);

        _fixture.DbContext.DispenseLines.Add(line);

        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, item.Id, warehouse.Id, dispensedQuantity, null,
            line.StockSourceKey, "PHARMACY-DISPENSE", lotNumber: "LOT-A", expiryDate: expiry, stockLotId: lot.Id);
        _fixture.DbContext.InventoryTransactions.Add(issue);
        await _fixture.DbContext.SaveChangesAsync();

        line.AttachInventoryTransaction(issue.Id);

        if (controlled)
        {
            await new ControlledDrugRegistrar(_fixture.DbContext).RecordDispenseAsync(
                location.Id, patient.Id, order.Id, [line], pharmacist.Id, null, _clock.UtcNow, CancellationToken.None);
        }

        dispense.BeginStockCommit();
        dispense.CompleteStockCommit(_clock.UtcNow, isComplete: false);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            order.Id, medicationOrder.Id, dispense.Id, line.Id, item.Id, warehouse.Id, location.Id, lot.Id,
            patient.Id, encounter.Id, witness.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
