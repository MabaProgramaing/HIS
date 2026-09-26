using GreenLand.Application.Features.Pharmacy.Doses;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events.Pharmacy;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The first-dose rules (spec §12; HIS-120), as pure functions.
/// </summary>
public class FirstDoseRulesTests
{
    private static readonly DateTimeOffset Verified = new(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void APriorityWithNoSlaIsNeverLate_RatherThanInstantlyLate()
    {
        // The queue board's convention, and it matters: a figure a hospital has not set must not
        // silently become zero and paint every order red.
        Assert.False(FirstDoseRules.IsLate(Verified, Verified.AddDays(7), null));
        Assert.False(FirstDoseRules.IsLate(Verified, Verified.AddDays(7), 0));
    }

    [Fact]
    public void AFirstDoseIsLateOnlyOnceItsSlaHasActuallyPassed()
    {
        Assert.False(FirstDoseRules.IsLate(Verified, Verified.AddMinutes(29), 30));
        Assert.True(FirstDoseRules.IsLate(Verified, Verified.AddMinutes(30), 30));
        Assert.True(FirstDoseRules.IsLate(Verified, Verified.AddMinutes(31), 30));
    }

    [Fact]
    public void ASilentGapIsSilence_NotAnOutcomeTheWardRecorded()
    {
        var scheduled = Verified;
        var now = scheduled.AddMinutes(90);

        // Nobody touched it, and the round is over: this is the case nothing else sees.
        Assert.True(FirstDoseRules.IsSilentGap(MedicationAdministrationStatus.Scheduled, scheduled, now, 60));

        // Still inside the round. A worklist that chases on the minute is one nobody opens.
        Assert.False(FirstDoseRules.IsSilentGap(MedicationAdministrationStatus.Scheduled, scheduled, scheduled.AddMinutes(30), 60));

        // The ward said something. That is HIS-094's list, with its own remedy — putting it here
        // too would mean two lists chasing the same dose and each assuming the other had it.
        foreach (var recorded in new[]
                 {
                     MedicationAdministrationStatus.Given,
                     MedicationAdministrationStatus.Missed,
                     MedicationAdministrationStatus.Held,
                     MedicationAdministrationStatus.Refused,
                 })
        {
            Assert.False(FirstDoseRules.IsSilentGap(recorded, scheduled, now, 60));
        }
    }

    [Fact]
    public void WhoIsHoldingItUp_IsAnswerable_BecauseLateWithoutWhoseIsUseless()
    {
        Assert.True(FirstDoseRules.IsPharmacySide(FirstDoseStage.AwaitingDispense));
        Assert.True(FirstDoseRules.IsPharmacySide(FirstDoseStage.AwaitingDelivery));

        // It is on the ward; the eMAR has not been touched. Pharmacy has done its part.
        Assert.False(FirstDoseRules.IsPharmacySide(FirstDoseStage.AwaitingAdministration));
    }

    [Fact]
    public void TheSlaIsReadPerPriority_AndStatIsTheTightest()
    {
        var sla = new FirstDoseSlaOptions();

        Assert.Equal(FirstDoseRules.BuiltInStatMinutes, sla.For(OrderPriority.Stat));
        Assert.Equal(FirstDoseRules.BuiltInUrgentMinutes, sla.For(OrderPriority.Urgent));
        Assert.Equal(FirstDoseRules.BuiltInRoutineMinutes, sla.For(OrderPriority.Routine));
        Assert.True(sla.For(OrderPriority.Stat) < sla.For(OrderPriority.Urgent));
        Assert.True(sla.For(OrderPriority.Urgent) < sla.For(OrderPriority.Routine));
    }

    [Fact]
    public void TheRecordOnlyEverMovesForward_AndEscalatesExactlyOnce()
    {
        var tracking = FirstDoseTracking.Open(Guid.NewGuid(), Guid.NewGuid(), OrderPriority.Stat, Verified);
        Assert.Equal(FirstDoseStage.AwaitingDispense, tracking.Stage);

        tracking.Advance(Verified.AddMinutes(5), Verified.AddMinutes(4), null, null);
        Assert.Equal(FirstDoseStage.AwaitingDelivery, tracking.Stage);

        tracking.Advance(Verified.AddMinutes(10), null, Verified.AddMinutes(9), null);
        Assert.Equal(FirstDoseStage.AwaitingAdministration, tracking.Stage);

        Assert.True(tracking.Breach(Verified.AddMinutes(40)));
        Assert.False(tracking.Breach(Verified.AddMinutes(45)));

        Assert.True(tracking.Escalate(Verified.AddMinutes(40), null));

        // Once. The guard is on the row rather than in the sweep, so a second sweep — or a second
        // process running one — cannot tell anybody twice.
        Assert.False(tracking.Escalate(Verified.AddMinutes(45), null));
        Assert.Single(tracking.DomainEvents.OfType<FirstDoseOverdueDomainEvent>());

        tracking.Advance(Verified.AddMinutes(50), null, null, Verified.AddMinutes(49), Guid.NewGuid());
        Assert.Equal(FirstDoseStage.Administered, tracking.Stage);
        Assert.False(tracking.IsOpen);

        // A later dispense on a continuing order says nothing about the first dose.
        tracking.Advance(Verified.AddHours(8), Verified.AddHours(7), Verified.AddHours(7), null);
        Assert.Equal(FirstDoseStage.Administered, tracking.Stage);
    }

    [Fact]
    public void ClosingWithoutADose_NeedsAReason_AndIsNotABreach()
    {
        var tracking = FirstDoseTracking.Open(Guid.NewGuid(), Guid.NewGuid(), OrderPriority.Routine, Verified);

        Assert.Throws<ArgumentException>(() => tracking.CloseWithoutAdministration(Verified.AddHours(1), "  "));

        tracking.CloseWithoutAdministration(Verified.AddHours(1), "The order was Discontinued.");

        Assert.Equal(FirstDoseStage.ClosedWithoutAdministration, tracking.Stage);
        Assert.False(tracking.IsOpen);
        Assert.Null(tracking.BreachedAt);

        // A closed row cannot be breached afterwards: an order somebody stopped is not a first dose
        // anybody is waiting for, and counting it late would make the list untrustworthy.
        Assert.False(tracking.Breach(Verified.AddDays(1)));
    }
}

/// <summary>
/// The first-dose worklist, the missed-dose worklist and the sweep, against a real order
/// (spec §12; HIS-120).
///
/// <para>
/// The case that matters here is <b>silence</b>. HIS-094 is driven by
/// <c>MedicationAdministrationRecordedDomainEvent</c>, which only fires when a nurse records
/// something; a dose that is simply never given raises nothing, so reconciliation never learns of
/// it. Everything below is about noticing that.
/// </para>
/// </summary>
public class FirstDoseTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));

    private IOptions<PharmacyOptions> Options() => Microsoft.Extensions.Options.Options.Create(new PharmacyOptions());

    private SweepFirstDosesCommandHandler Sweep() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _clock, Options());

    private FirstDoseWorklistQueryHandler Worklist() => new(_fixture.DbContext, _clock, Options());

    private MissedDoseWorklistQueryHandler Missed() => new(_fixture.DbContext, _clock, Options());

    // ---- Starting the clock ---------------------------------------------------------------------

    [Fact]
    public async Task VerifyingAnInpatientOrder_StartsTheClock_AndVerifyingItAgainDoesNotRestartIt()
    {
        var world = await BuildAsync();

        await StartClockAsync(world.PharmacyOrderId);

        var tracking = await _fixture.DbContext.FirstDoseTrackings.AsNoTracking().SingleAsync();
        Assert.Equal(world.PharmacyOrderId, tracking.PharmacyOrderId);
        Assert.Equal(FirstDoseStage.AwaitingDispense, tracking.Stage);
        Assert.Equal(_clock.UtcNow, tracking.VerifiedAt);

        // A re-verified or amended order runs the same code again. One row, and the clock still
        // starts where it started — otherwise an amendment would erase the wait it caused.
        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromHours(2));
        await StartClockAsync(world.PharmacyOrderId);

        var still = await _fixture.DbContext.FirstDoseTrackings.AsNoTracking().SingleAsync();
        Assert.Equal(tracking.VerifiedAt, still.VerifiedAt);
    }

    [Fact]
    public async Task AnOutpatientOrder_IsNotAFirstDoseAnybodyIsWaitingOnAWardFor()
    {
        var world = await BuildAsync(admit: false);

        await StartClockAsync(world.PharmacyOrderId);

        // §12 is about a ward waiting for a medicine that has not arrived. An outpatient collects at
        // the counter, and HIS-084 already tracks that with its own clock.
        Assert.Empty(await _fixture.DbContext.FirstDoseTrackings.AsNoTracking().ToListAsync());
    }

    // ---- The SLA -----------------------------------------------------------------------------------

    [Fact]
    public async Task AStatFirstDoseBreachesItsSla_AndEscalatesExactlyOnce()
    {
        var world = await BuildAsync(priority: OrderPriority.Stat);
        await StartClockAsync(world.PharmacyOrderId);

        // Inside the STAT SLA: nothing to say yet.
        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromMinutes(20));
        var early = await Sweep().Handle(new SweepFirstDosesCommand(), CancellationToken.None);

        Assert.True(early.IsSuccess, early.IsFailure ? early.FirstError.Message : null);
        Assert.Equal(0, early.Value.NewlyBreached);
        Assert.Equal(0, early.Value.Escalated);

        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromMinutes(20));
        var breached = await Sweep().Handle(new SweepFirstDosesCommand(), CancellationToken.None);

        Assert.Equal(1, breached.Value.NewlyBreached);
        Assert.Equal(1, breached.Value.Escalated);

        // The sweep runs every five minutes for as long as the dose is outstanding. It must not
        // tell anybody again — an escalation people learn to ignore is worse than none.
        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromMinutes(30));
        var again = await Sweep().Handle(new SweepFirstDosesCommand(), CancellationToken.None);

        Assert.Equal(0, again.Value.NewlyBreached);
        Assert.Equal(0, again.Value.Escalated);

        _fixture.DbContext.ChangeTracker.Clear();
        var row = await _fixture.DbContext.FirstDoseTrackings.AsNoTracking().SingleAsync();
        Assert.NotNull(row.BreachedAt);
        Assert.NotNull(row.EscalatedAt);
        Assert.True(row.IsOpen);
    }

    [Fact]
    public async Task ARoutineOrderIsNotLateAtTheHourAStatOneIs()
    {
        var routine = await BuildAsync();
        await StartClockAsync(routine.PharmacyOrderId);

        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromMinutes(90));
        var swept = await Sweep().Handle(new SweepFirstDosesCommand(), CancellationToken.None);

        // Ninety minutes is a breach for STAT and nowhere near one for routine. The SLA is per
        // priority precisely so that one list can hold both without crying wolf about the routine.
        Assert.Equal(0, swept.Value.NewlyBreached);
    }

    [Fact]
    public async Task TheFirstDoseBeingGiven_StopsTheClockAndClosesTheRow()
    {
        var world = await BuildAsync(priority: OrderPriority.Stat);
        await StartClockAsync(world.PharmacyOrderId);

        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromMinutes(15));
        await AddAdministrationAsync(world, MedicationAdministrationStatus.Given);

        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromMinutes(5));
        var swept = await Sweep().Handle(new SweepFirstDosesCommand(), CancellationToken.None);

        Assert.Equal(1, swept.Value.Administered);
        Assert.Equal(0, swept.Value.NewlyBreached);

        _fixture.DbContext.ChangeTracker.Clear();
        var row = await _fixture.DbContext.FirstDoseTrackings.AsNoTracking().SingleAsync();

        Assert.Equal(FirstDoseStage.Administered, row.Stage);
        Assert.False(row.IsOpen);
        Assert.NotNull(row.AdministeredAt);

        // Long past the SLA now, and it must stay closed rather than turn red retrospectively.
        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromHours(4));
        var after = await Sweep().Handle(new SweepFirstDosesCommand(), CancellationToken.None);
        Assert.Equal(0, after.Value.Evaluated);
    }

    [Fact]
    public async Task ADiscontinuedOrder_ClosesWithoutABreach()
    {
        var world = await BuildAsync(priority: OrderPriority.Stat);
        await StartClockAsync(world.PharmacyOrderId);

        var order = await _fixture.DbContext.PharmacyOrders.SingleAsync(o => o.Id == world.PharmacyOrderId);
        order.Discontinue(_clock.UtcNow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromHours(3));
        var swept = await Sweep().Handle(new SweepFirstDosesCommand(), CancellationToken.None);

        // Nobody is waiting for it. Counting a stopped order as a late first dose is how a
        // worklist becomes something people close without reading.
        Assert.Equal(1, swept.Value.ClosedWithoutDose);
        Assert.Equal(0, swept.Value.NewlyBreached);
        Assert.Equal(0, swept.Value.Escalated);

        _fixture.DbContext.ChangeTracker.Clear();
        var row = await _fixture.DbContext.FirstDoseTrackings.AsNoTracking().SingleAsync();
        Assert.Equal(FirstDoseStage.ClosedWithoutAdministration, row.Stage);
        Assert.Null(row.BreachedAt);
        Assert.Contains("Discontinued", row.ClosureReason);
    }

    [Fact]
    public async Task AWardRecordedRefusal_ClosesTheRow_BecauseHis094OwnsWhatHappensNext()
    {
        var world = await BuildAsync(priority: OrderPriority.Stat);
        await StartClockAsync(world.PharmacyOrderId);

        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromMinutes(20));
        await AddAdministrationAsync(world, MedicationAdministrationStatus.Refused);

        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromHours(2));
        var swept = await Sweep().Handle(new SweepFirstDosesCommand(), CancellationToken.None);

        // The ward said something, so this is no longer silence — and the medicine itself is dose
        // reconciliation's business. Two lists chasing one dose is the thing to avoid.
        Assert.Equal(1, swept.Value.ClosedWithoutDose);
        Assert.Equal(0, swept.Value.Escalated);

        _fixture.DbContext.ChangeTracker.Clear();
        var row = await _fixture.DbContext.FirstDoseTrackings.AsNoTracking().SingleAsync();
        Assert.Contains("Refused", row.ClosureReason);
    }

    // ---- The worklists -------------------------------------------------------------------------------

    [Fact]
    public async Task TheWorklistSaysWhereItStopped_AndWhoIsHoldingItUp()
    {
        var world = await BuildAsync(priority: OrderPriority.Stat);
        await StartClockAsync(world.PharmacyOrderId);

        _clock.UtcNow = _clock.UtcNow.Add(TimeSpan.FromMinutes(45));
        await Sweep().Handle(new SweepFirstDosesCommand(), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var worklist = await Worklist().Handle(new FirstDoseWorklistQuery(), CancellationToken.None);

        Assert.True(worklist.IsSuccess, worklist.IsFailure ? worklist.FirstError.Message : null);
        var row = Assert.Single(worklist.Value);

        Assert.Equal(world.WardId, row.WardId);
        Assert.Equal("Medical Ward", row.WardName);
        Assert.Equal(FirstDoseStage.AwaitingDispense, row.Stage);
        Assert.True(row.IsPharmacySide);
        Assert.True(row.IsSlaBreached);
        Assert.Equal(FirstDoseRules.BuiltInStatMinutes, row.SlaMinutes);
        Assert.Equal(45, row.ElapsedMinutes);

        // The ward filter is what makes the list usable from a ward screen rather than only a
        // pharmacy one.
        var elsewhere = await Worklist().Handle(new FirstDoseWorklistQuery(WardId: Guid.NewGuid()), CancellationToken.None);
        Assert.Empty(elsewhere.Value);
    }

    [Fact]
    public async Task ASilentScheduledDose_ReachesTheMissedWorklist_AndOneTheWardAnsweredDoesNot()
    {
        var world = await BuildAsync();

        // Scheduled three hours ago and never touched. No event was ever raised for it, which is
        // the whole point: HIS-094 cannot see this dose at all.
        await AddAdministrationAsync(world, MedicationAdministrationStatus.Scheduled, hoursAgo: 3);

        var missed = await Missed().Handle(new MissedDoseWorklistQuery(), CancellationToken.None);

        Assert.True(missed.IsSuccess, missed.IsFailure ? missed.FirstError.Message : null);
        var row = Assert.Single(missed.Value);
        Assert.Equal(world.WardId, row.WardId);
        Assert.Equal(180, row.MinutesLate);
        Assert.Equal(world.PharmacyOrderId, row.PharmacyOrderId);

        // Nothing has been dispensed, so nothing is sitting undelivered; the flag is about medicine
        // that left the pharmacy and never arrived, which is a different conversation.
        Assert.False(row.HasUndeliveredDispense);
    }

    [Fact]
    public async Task ADoseInsideItsRound_AndOneTheWardRecorded_AreBothOffTheMissedWorklist()
    {
        var world = await BuildAsync();

        // Ten minutes past its time: the round may still be running.
        await AddAdministrationAsync(world, MedicationAdministrationStatus.Scheduled, minutesAgo: 10);

        // And one the ward answered — HIS-094's list, not this one.
        await AddAdministrationAsync(world, MedicationAdministrationStatus.Missed, hoursAgo: 4);

        var missed = await Missed().Handle(new MissedDoseWorklistQuery(), CancellationToken.None);

        Assert.True(missed.IsSuccess);
        Assert.Empty(missed.Value);
    }

    // ---- The world ------------------------------------------------------------------------------------

    private sealed record World(Guid PharmacyOrderId, Guid MedicationOrderId, Guid PatientId, Guid WardId);

    private async Task StartClockAsync(Guid pharmacyOrderId)
    {
        var order = await _fixture.DbContext.PharmacyOrders.SingleAsync(o => o.Id == pharmacyOrderId);

        await FirstDoseClock.StartAsync(_fixture.DbContext, order, _clock.UtcNow, CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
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

    private async Task<World> BuildAsync(OrderPriority priority = OrderPriority.Routine, bool admit = true)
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

        if (admit)
        {
            db.Admissions.Add(Admission.Create(
                patient.Id, AdmissionType.Emergency, AdmissionSource.EmergencyDepartment, pharmacist.Id,
                ward.Id, room.Id, bed.Id, _clock.UtcNow.AddDays(-2), encounter.Id));
        }

        var concept = MedicationConcept.Create("TEST-1", "Test medicine", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Test medicine", "1 g", MedicationRoute.IV, "TDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Test medicine 1 g", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), _clock.UtcNow.AddMinutes(-5), concept.Id);

        if (priority is not OrderPriority.Routine)
            order.SetPriority(priority);

        db.PharmacyOrders.Add(order);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(order.Id, medicationOrder.Id, patient.Id, ward.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
