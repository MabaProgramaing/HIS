using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Pharmacy.Doses;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>The dose-reconciliation rules on their own (spec §25, §27; HIS-094).</summary>
public class DoseReconciliationRulesTests
{
    [Fact]
    public void ADelayedDoseIsNotAMissedOne()
    {
        // A late dose is still going to be given. Putting it on the worklist would fill the list
        // with rows that resolve themselves, which is how a worklist stops being opened.
        Assert.False(DoseReconciliation.WasNotGiven(MedicationAdministrationStatus.Delayed));
        Assert.False(DoseReconciliation.WasNotGiven(MedicationAdministrationStatus.Given));
        Assert.False(DoseReconciliation.WasNotGiven(MedicationAdministrationStatus.Scheduled));

        Assert.True(DoseReconciliation.WasNotGiven(MedicationAdministrationStatus.Held));
        Assert.True(DoseReconciliation.WasNotGiven(MedicationAdministrationStatus.Refused));
        Assert.True(DoseReconciliation.WasNotGiven(MedicationAdministrationStatus.Missed));
        Assert.True(DoseReconciliation.WasNotGiven(MedicationAdministrationStatus.NotGiven));
    }

    [Fact]
    public void ADoseIsNotChasedTheMinuteItsTimePasses()
    {
        var scheduled = new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);

        // Wards give medicines in a round; the window is what keeps the list worth reading.
        Assert.False(DoseReconciliation.IsPastScheduleWindow(scheduled, scheduled.AddMinutes(30), 60));
        Assert.True(DoseReconciliation.IsPastScheduleWindow(scheduled, scheduled.AddMinutes(60), 60));
        Assert.True(DoseReconciliation.IsPastScheduleWindow(scheduled, scheduled.AddHours(3), 60));
    }

    [Fact]
    public void ThreeRefusalsOnOneOrderIsAPattern()
    {
        Assert.False(DoseReconciliation.ShouldRaiseReview(2, 3));
        Assert.True(DoseReconciliation.ShouldRaiseReview(3, 3));
        Assert.True(DoseReconciliation.ShouldRaiseReview(9, 3));

        // A threshold of zero switches the review off rather than firing on every order.
        Assert.False(DoseReconciliation.ShouldRaiseReview(5, 0));
    }

    [Fact]
    public void OutstandingIsWhereADoseStarts_NotSomethingAnybodyDecides()
    {
        var dose = DoseDisposition.Record(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            DateTimeOffset.UtcNow, MedicationAdministrationStatus.Refused, DateTimeOffset.UtcNow);

        Assert.True(dose.NeedsReconciliation);

        Assert.Throws<ArgumentException>(() => dose.RecordAction(
            DoseDispositionAction.Outstanding, DateTimeOffset.UtcNow, Guid.NewGuid()));

        // A returned dose has to name the return it came back on: that is the link to the stock.
        Assert.Throws<ArgumentException>(() => dose.RecordAction(
            DoseDispositionAction.Returned, DateTimeOffset.UtcNow, Guid.NewGuid()));

        dose.RecordAction(DoseDispositionAction.Returned, DateTimeOffset.UtcNow, Guid.NewGuid(), Guid.NewGuid());

        Assert.False(dose.NeedsReconciliation);
    }

    [Fact]
    public void ADoseGivenAfterItWasHeld_ClearsItselfHonestly()
    {
        var dose = DoseDisposition.Record(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            DateTimeOffset.UtcNow, MedicationAdministrationStatus.Held, DateTimeOffset.UtcNow);

        Assert.True(dose.NeedsReconciliation);

        dose.UpdateStatus(MedicationAdministrationStatus.Given, DateTimeOffset.UtcNow);

        // Off the worklist, and the row says why rather than pretending somebody decided something.
        Assert.False(dose.NeedsReconciliation);
        Assert.Equal(DoseDispositionAction.NoActionNeeded, dose.Action);

        // A decision already taken is not overwritten by the ward changing its mind later.
        var actioned = DoseDisposition.Record(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            DateTimeOffset.UtcNow, MedicationAdministrationStatus.Missed, DateTimeOffset.UtcNow);

        actioned.RecordAction(DoseDispositionAction.Wasted, DateTimeOffset.UtcNow, Guid.NewGuid());
        actioned.UpdateStatus(MedicationAdministrationStatus.Given, DateTimeOffset.UtcNow);

        Assert.Equal(DoseDispositionAction.Wasted, actioned.Action);
    }
}

/// <summary>The inbox, the worklist and the dose-level summary against a real order (HIS-094).</summary>
public class DoseDispositionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeInboxGuard _inbox = new();

    private MedicationAdministrationPharmacyIntakeHandler Intake() =>
        new(_fixture.DbContext, _inbox, _clock);

    private DosesToReconcileQueryHandler Worklist() => new(_fixture.DbContext, _clock);

    [Fact]
    public async Task AHeldDose_ReachesTheWorklist_AndReplayingTheEventChangesNothing()
    {
        var world = await BuildAsync();
        var administration = await AddAdministrationAsync(world, MedicationAdministrationStatus.Held, hoursAgo: 3);

        await IntakeAsync(administration);
        await IntakeAsync(administration);

        _fixture.DbContext.ChangeTracker.Clear();

        // One row for one administration, however many times the event arrives.
        var dose = await _fixture.DbContext.DoseDispositions.SingleAsync();
        Assert.Equal(administration, dose.MedicationAdministrationId);
        Assert.Equal(world.PharmacyOrderId, dose.PharmacyOrderId);
        Assert.True(dose.NeedsReconciliation);

        var worklist = await Worklist().Handle(new DosesToReconcileQuery(), CancellationToken.None);

        Assert.True(worklist.IsSuccess, worklist.IsFailure ? worklist.FirstError.Message : null);
        var row = Assert.Single(worklist.Value);
        Assert.Equal(world.WardId, row.WardId);
        Assert.Equal(MedicationAdministrationStatus.Held, row.AdministrationStatus);
    }

    [Fact]
    public async Task AGivenDose_IsNotOnTheWorklist_AndNeitherIsOneStillInsideItsWindow()
    {
        var world = await BuildAsync();

        await IntakeAsync(await AddAdministrationAsync(world, MedicationAdministrationStatus.Given, hoursAgo: 3));

        // Missed, but only ten minutes ago: the round may still be running.
        await IntakeAsync(await AddAdministrationAsync(world, MedicationAdministrationStatus.Missed, minutesAgo: 10));

        _fixture.DbContext.ChangeTracker.Clear();

        var worklist = await Worklist().Handle(new DosesToReconcileQuery(), CancellationToken.None);

        Assert.True(worklist.IsSuccess);
        Assert.Empty(worklist.Value);
    }

    [Fact]
    public async Task AnAdministrationForSomethingPharmacyNeverDispensed_IsIgnored()
    {
        var world = await BuildAsync();

        // A floor-stock item or the patient's own supply: there is no pharmacy order, so there is
        // nothing for pharmacy to reconcile and nothing goes on the worklist.
        var encounterId = await _fixture.DbContext.Encounters
            .Where(e => e.PatientId == world.PatientId).Select(e => e.Id).FirstAsync();

        var wardStock = MedicationOrder.Create(
            world.PatientId, encounterId, "Paracetamol", "500 mg", MedicationRoute.Oral, "PRN",
            new DateOnly(2026, 6, 1), _currentUser.UserId!.Value, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(wardStock);
        await _fixture.DbContext.SaveChangesAsync();

        var orphan = MedicationAdministration.Create(
            world.PatientId, wardStock.Id, "Paracetamol", _clock.UtcNow.AddHours(-3), "500 mg", "Oral");
        orphan.RecordNotGiven(MedicationAdministrationStatus.Missed, _currentUser.UserId!.Value, _clock.UtcNow, "Ward stock");
        _fixture.DbContext.MedicationAdministrations.Add(orphan);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await IntakeAsync(orphan.Id);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Empty(await _fixture.DbContext.DoseDispositions.ToListAsync());
    }

    [Fact]
    public async Task SayingWhatHappenedToADose_ClearsItFromTheWorklist()
    {
        var world = await BuildAsync();
        var administration = await AddAdministrationAsync(world, MedicationAdministrationStatus.Refused, hoursAgo: 4);

        await IntakeAsync(administration);
        _fixture.DbContext.ChangeTracker.Clear();

        var dose = await _fixture.DbContext.DoseDispositions.AsNoTracking().SingleAsync();

        var recorded = await new RecordDoseDispositionCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new RecordDoseDispositionCommand(dose.Id, DoseDispositionAction.Wasted, Notes: "Destroyed on the ward"),
                CancellationToken.None);

        Assert.True(recorded.IsSuccess, recorded.IsFailure ? recorded.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
        var worklist = await Worklist().Handle(new DosesToReconcileQuery(), CancellationToken.None);

        Assert.Empty(worklist.Value);

        var after = await _fixture.DbContext.DoseDispositions.AsNoTracking().SingleAsync();
        Assert.Equal(DoseDispositionAction.Wasted, after.Action);
        Assert.Equal(_currentUser.UserId, after.ActionByUserId);
    }

    [Fact]
    public async Task ThreeRefusalsOnOneOrder_RaiseTheReview()
    {
        var world = await BuildAsync();

        foreach (var hours in new[] { 6, 5, 4 })
            await IntakeAsync(await AddAdministrationAsync(world, MedicationAdministrationStatus.Refused, hoursAgo: hours));

        _fixture.DbContext.ChangeTracker.Clear();

        var summary = await new DoseReconciliationSummaryQueryHandler(_fixture.DbContext, Options.Create(new PharmacyOptions()))
            .Handle(new DoseReconciliationSummaryQuery(world.PharmacyOrderId), CancellationToken.None);

        Assert.True(summary.IsSuccess);
        Assert.Equal(3, summary.Value.TotalDoses);
        Assert.Equal(3, summary.Value.RefusedOrMissedCount);
        Assert.Equal(3, summary.Value.OutstandingCount);
        Assert.True(summary.Value.ShouldReview);

        // A hospital that wants a longer fuse sets one.
        var lenient = await new DoseReconciliationSummaryQueryHandler(
                _fixture.DbContext, Options.Create(new PharmacyOptions { DoseReviewThreshold = 10 }))
            .Handle(new DoseReconciliationSummaryQuery(world.PharmacyOrderId), CancellationToken.None);

        Assert.False(lenient.Value.ShouldReview);
    }

    private async Task IntakeAsync(Guid administrationId)
    {
        await Intake().Handle(
            new DomainEventNotification<MedicationAdministrationRecordedDomainEvent>(
                new MedicationAdministrationRecordedDomainEvent(
                    administrationId, Guid.NewGuid(), "Test medicine", MedicationAdministrationStatus.Held)),
            CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();
    }

    private async Task<Guid> AddAdministrationAsync(
        World world, MedicationAdministrationStatus status, int hoursAgo = 0, int minutesAgo = 0)
    {
        var scheduledAt = _clock.UtcNow.AddHours(-hoursAgo).AddMinutes(-minutesAgo);

        var administration = MedicationAdministration.Create(
            world.PatientId, world.MedicationOrderId, "Test medicine", scheduledAt, "1 g", "IV");

        if (status is MedicationAdministrationStatus.Given)
            administration.RecordGiven(_currentUser.UserId!.Value, scheduledAt);
        else if (status is not MedicationAdministrationStatus.Scheduled)
            administration.RecordNotGiven(status, _currentUser.UserId!.Value, scheduledAt, "Ward recorded");

        _fixture.DbContext.MedicationAdministrations.Add(administration);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return administration.Id;
    }

    private sealed record World(Guid PharmacyOrderId, Guid MedicationOrderId, Guid PatientId, Guid WardId);

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-2), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var ward = Ward.Create("W1", "Medical Ward");
        db.Wards.Add(ward);
        await db.SaveChangesAsync();

        var room = Room.Create(ward.Id, "R1");
        db.Rooms.Add(room);
        await db.SaveChangesAsync();

        var bed = Bed.Create(room.Id, "B1");
        db.Beds.Add(bed);
        await db.SaveChangesAsync();

        var admission = Admission.Create(
            patient.Id, AdmissionType.Emergency, AdmissionSource.EmergencyDepartment, pharmacist.Id,
            ward.Id, room.Id, bed.Id, _clock.UtcNow.AddDays(-2), encounter.Id);
        db.Admissions.Add(admission);

        var concept = MedicationConcept.Create("TEST-1", "Test medicine", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Test medicine", "1 g", MedicationRoute.IV, "TDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Test medicine 1 g", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), _clock.UtcNow.AddDays(-1), concept.Id);
        db.PharmacyOrders.Add(order);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(order.Id, medicationOrder.Id, patient.Id, ward.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
