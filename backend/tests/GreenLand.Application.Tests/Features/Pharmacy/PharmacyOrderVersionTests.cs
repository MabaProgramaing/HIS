using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Routing;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Order amendments as versions (spec §15, §12; HIS-082): a modification creates the next version
/// linked to the one it replaced, the previous version keeps its text and its dispenses, a replayed
/// EMR message changes nothing, and held / discontinued orders get their own lanes on the board.
/// </summary>
public class PharmacyOrderVersionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private MedicationOrderPrescribedPharmacyIntakeHandler Prescribed() =>
        new(_fixture.DbContext, _clock, new InboxGuard(_fixture.DbContext, _clock), new PharmacyRoutingService(_fixture.DbContext));

    private MedicationOrderStatusChangedPharmacyIntakeHandler StatusChanged() =>
        new(_fixture.DbContext, _clock, PharmacyTestData.Reservations(_fixture, _clock), new InboxGuard(_fixture.DbContext, _clock), new PharmacyRoutingService(_fixture.DbContext));

    private GetQueueBoardQueryHandler Board() =>
        new(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions()));

    private GetPharmacyOrderVersionsQueryHandler Versions() => new(_fixture.DbContext);

    [Fact]
    public async Task AnAmendment_CreatesTheNextVersionLinkedToTheOneItReplaced()
    {
        var world = await SeedAsync();
        await IntakeAsync(world);

        var v1 = await CurrentAsync(world);
        Assert.Equal(1, v1.OrderVersion);
        Assert.Null(v1.SupersedesPharmacyOrderId);

        await AmendClinicalOrderAsync(world, dose: "1 g");
        await NotifyStatusChangedAsync(world, MedicationOrderStatus.Active);

        var v2 = await CurrentAsync(world);
        Assert.NotEqual(v1.Id, v2.Id);
        Assert.Equal(2, v2.OrderVersion);
        Assert.Equal(v1.Id, v2.SupersedesPharmacyOrderId);
        Assert.Equal(PharmacyOrderStatus.Received, v2.Status);

        // v1 is frozen where it stood, not rewritten.
        var frozen = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == v1.Id);
        Assert.False(frozen.IsCurrentVersion);
        Assert.Equal(PharmacyOrderStatus.Superseded, frozen.Status);
        Assert.Equal("500 mg", frozen.DoseDisplay);
        Assert.Equal("1 g", v2.DoseDisplay);
    }

    [Fact]
    public async Task AReplayedOrderMessage_IsANoOp()
    {
        var world = await SeedAsync();
        await IntakeAsync(world);
        await AmendClinicalOrderAsync(world, dose: "1 g");

        // The same event delivered three times: the amendment is applied once.
        await NotifyStatusChangedAsync(world, MedicationOrderStatus.Active);
        await NotifyStatusChangedAsync(world, MedicationOrderStatus.Active);
        await NotifyStatusChangedAsync(world, MedicationOrderStatus.Active);

        // And the original prescription event, re-delivered, does not create a second queue entry.
        await IntakeAsync(world);

        var versions = await _fixture.DbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.MedicationOrderId == world.MedicationOrderId)
            .ToListAsync();

        Assert.Equal(2, versions.Count);
        Assert.Single(versions, o => o.IsCurrentVersion);
        Assert.Equal([1, 2], versions.Select(o => o.OrderVersion).Order());
    }

    [Fact]
    public async Task AnUnchangedOrderMessage_DoesNotCreateAVersion()
    {
        // The guard that stops an unrelated touch of the clinical order from discarding a valid
        // verification: nothing clinically material moved, so nothing is superseded.
        var world = await SeedAsync();
        await IntakeAsync(world);

        await AmendClinicalOrderAsync(world, indication: "Chest infection");
        await NotifyStatusChangedAsync(world, MedicationOrderStatus.Active);

        var order = await CurrentAsync(world);
        Assert.Equal(1, order.OrderVersion);
    }

    [Fact]
    public async Task AHold_PausesTheOrder_AndAResumePutsItBackWhereItWas()
    {
        var world = await SeedAsync();
        await IntakeAsync(world);

        var order = await TrackedCurrentAsync(world);
        order.MarkReadyForPreparation(_clock.UtcNow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await HoldClinicalOrderAsync(world);
        await NotifyStatusChangedAsync(world, MedicationOrderStatus.OnHold);

        var held = await CurrentAsync(world);
        Assert.Equal(PharmacyOrderStatus.OnHold, held.Status);
        Assert.Equal(PharmacyOrderStatus.ReadyForPreparation, held.StatusBeforeHold);

        // A held order is not dispensable, which is what pauses the cycle fill (HIS-054).
        Assert.False(held.AllowsDispensing);

        await ResumeClinicalOrderAsync(world);
        await NotifyStatusChangedAsync(world, MedicationOrderStatus.Active);

        var resumed = await CurrentAsync(world);
        Assert.Equal(PharmacyOrderStatus.ReadyForPreparation, resumed.Status);
        Assert.Null(resumed.StatusBeforeHold);
        Assert.Equal(1, resumed.OrderVersion);
    }

    [Fact]
    public async Task ADiscontinuation_StopsDispensingAndKeepsItsReason()
    {
        var world = await SeedAsync();
        await IntakeAsync(world);

        await DiscontinueClinicalOrderAsync(world, "Rash");
        await NotifyStatusChangedAsync(world, MedicationOrderStatus.Discontinued);

        var order = await CurrentAsync(world);
        Assert.Equal(PharmacyOrderStatus.Discontinued, order.Status);
        Assert.Equal("Rash", order.AmendmentReason);
        Assert.False(order.AllowsDispensing);
        Assert.True(order.IsClosed);
    }

    [Fact]
    public async Task TheBoard_RefusesToDragACardIntoAClinicalLane()
    {
        var world = await SeedAsync();
        var order = await AddOrderAsync(world, "Plain");

        var handler = new MoveQueueOrdersCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);

        var toModified = await handler.Handle(new MoveQueueOrdersCommand([order], QueueStage.Modified), CancellationToken.None);
        Assert.Equal("PharmacyOrder.AmendmentIsClinical", Assert.Single(toModified.Value.Outcomes).Code);

        var toDiscontinued = await handler.Handle(new MoveQueueOrdersCommand([order], QueueStage.Discontinued), CancellationToken.None);
        Assert.Equal("PharmacyOrder.DiscontinuationIsClinical", Assert.Single(toDiscontinued.Value.Outcomes).Code);

        // Held is the one the pharmacy may set itself: parking an order is pharmacy's own decision.
        var toHeld = await handler.Handle(new MoveQueueOrdersCommand([order], QueueStage.Held), CancellationToken.None);
        Assert.True(Assert.Single(toHeld.Value.Outcomes).Succeeded);
    }

    [Fact]
    public async Task TheVersionHistory_ReadsTheWholeChainFromAnyVersion()
    {
        var world = await SeedAsync();
        var v1 = await AddOrderAsync(world, "Amoxicillin 500 mg");
        var v2 = await AmendPharmacyOrderAsync(v1, "Amoxicillin 250 mg", MedicationRoute.Oral);

        // Asked from the superseded version, as a pharmacist arriving from an old dispense would.
        var result = await Versions().Handle(new GetPharmacyOrderVersionsQuery(v1), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([1, 2], result.Value.Select(v => v.OrderVersion));

        var first = result.Value[0];
        Assert.False(first.IsCurrentVersion);
        Assert.Null(first.Amendment);

        var second = result.Value[1];
        Assert.True(second.IsCurrentVersion);
        Assert.NotNull(second.Amendment);
        Assert.Equal(v1, second.Amendment!.PreviousPharmacyOrderId);
        Assert.True(second.Amendment.MedicationChanged);
        Assert.Equal("Amoxicillin 500 mg", second.Amendment.PreviousMedicationDisplay);
    }

    // ---- Fixture -----------------------------------------------------------------------------

    private sealed record World(Guid PatientId, Guid EncounterId, Guid PharmacistId, Guid MedicationOrderId);

    private async Task<World> SeedAsync()
    {
        await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);
        await _fixture.DbContext.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(patient.Id, encounter.Id, pharmacist.Id, medicationOrder.Id);
    }

    private async Task IntakeAsync(World world)
    {
        await Prescribed().Handle(
            new DomainEventNotification<MedicationOrderPrescribedDomainEvent>(
                new MedicationOrderPrescribedDomainEvent(world.MedicationOrderId, world.PatientId, world.EncounterId, "Amoxicillin")),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task NotifyStatusChangedAsync(World world, MedicationOrderStatus status)
    {
        await StatusChanged().Handle(
            new DomainEventNotification<MedicationOrderStatusChangedDomainEvent>(
                new MedicationOrderStatusChangedDomainEvent(
                    world.MedicationOrderId, world.PatientId, MedicationOrderStatus.Active, status)),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// The EMR owns medication orders and has no amend command yet (that is out of this task's
    /// scope), so the clinical row is changed the way an EMR edit would change it: through EF, on the
    /// properties the entity keeps private. What matters here is that pharmacy reacts correctly to a
    /// clinical order whose text has moved.
    /// </summary>
    private async Task AmendClinicalOrderAsync(World world, string? dose = null, string? indication = null)
    {
        var order = await _fixture.DbContext.MedicationOrders.SingleAsync(o => o.Id == world.MedicationOrderId);
        var entry = _fixture.DbContext.Entry(order);

        if (dose is not null)
            entry.Property(nameof(MedicationOrder.Dose)).CurrentValue = dose;

        if (indication is not null)
            entry.Property(nameof(MedicationOrder.Indication)).CurrentValue = indication;

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task HoldClinicalOrderAsync(World world) => ArrangeClinicalAsync(world, o => o.Hold());

    private Task ResumeClinicalOrderAsync(World world) => ArrangeClinicalAsync(world, o => o.Resume());

    private Task DiscontinueClinicalOrderAsync(World world, string reason) =>
        ArrangeClinicalAsync(world, o => o.Discontinue(reason));

    private async Task ArrangeClinicalAsync(World world, Action<MedicationOrder> arrange)
    {
        var order = await _fixture.DbContext.MedicationOrders.SingleAsync(o => o.Id == world.MedicationOrderId);
        arrange(order);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task<PharmacyOrder> CurrentAsync(World world) =>
        _fixture.DbContext.PharmacyOrders.AsNoTracking()
            .SingleAsync(o => o.MedicationOrderId == world.MedicationOrderId && o.IsCurrentVersion);

    private Task<PharmacyOrder> TrackedCurrentAsync(World world) =>
        _fixture.DbContext.PharmacyOrders
            .SingleAsync(o => o.MedicationOrderId == world.MedicationOrderId && o.IsCurrentVersion);

    /// <summary>A second pharmacy order on its own clinical order, for the board tests.</summary>
    private async Task<Guid> AddOrderAsync(World world, string display)
    {
        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, display, "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), world.PharmacistId, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, display, MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, doseDisplay: "500 mg", frequencyDisplay: "TDS");
        _fixture.DbContext.PharmacyOrders.Add(order);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return order.Id;
    }

    private async Task<Guid> AmendPharmacyOrderAsync(Guid orderId, string display, MedicationRoute route)
    {
        var order = await _fixture.DbContext.PharmacyOrders.SingleAsync(o => o.Id == orderId);

        var next = order.Amend(
            _clock.UtcNow, display, route, order.StartDate, order.MedicationConceptId,
            order.DoseDisplay, order.DoseValue, order.DoseUnitItemId, order.FrequencyDisplay,
            order.EndDate, order.Priority, order.Instructions);

        _fixture.DbContext.PharmacyOrders.Add(next);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return next.Id;
    }

    private async Task ArrangeAsync(Guid orderId, Action<PharmacyOrder> arrange)
    {
        var order = await _fixture.DbContext.PharmacyOrders.SingleAsync(o => o.Id == orderId);
        arrange(order);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();
}
