using GreenLand.Application.Features.Pharmacy.Outpatient;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// A prescription whose validity window has closed leaves the active list (HIS-210).
///
/// <para>
/// <b>What was NOT wrong, stated first because it bounds everything below.</b> Dispensing was never
/// affected. <c>OutpatientPrescription.RefillBlock</c> returns <c>RefillBlockReason.Expired</c> from
/// <c>today &gt; validUntil</c> <i>before</i> it looks at the status, so a prescription past its window
/// already could not be filled and the pharmacist already saw the right sentence. There was no
/// patient-safety hole, and <see cref="TheRefillDecisionIsStillDateDerived_NotStatusDerived"/> exists so a
/// later change cannot quietly make the status the gate instead.
/// </para>
///
/// <para>
/// <b>What was wrong.</b> <c>Expire()</c> was the only writer of <c>Expired</c> and nothing called it, so
/// the active-prescriptions list — which filters the stored status — kept every prescription forever after
/// its window closed, showing pharmacists entries guaranteed to refuse at the counter. The status was also
/// unreachable in the database: no row could hold it.
/// </para>
/// </summary>
public class OutpatientPrescriptionExpirySweepTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 20, 8, 0, 0, TimeSpan.Zero));

    private static readonly DateOnly WindowOpened = new(2026, 6, 1);
    private static readonly DateOnly WindowClosed = new(2026, 6, 10);
    private static readonly DateOnly StillOpen = new(2026, 12, 31);

    private Guid _patientId;
    private Guid _encounterId;
    private Guid _prescriberId;

    public OutpatientPrescriptionExpirySweepTests()
    {
        var db = _fixture.DbContext;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        var prescriber = AppUser.Create(
            "prescriber", "hash", PersonName.Create("Pat", "Prescriber"), ContactInfo.Create("pat@example.test"));
        db.Patients.Add(patient);
        db.AppUsers.Add(prescriber);
        db.SaveChanges();

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Review", "Main", _clock.UtcNow);
        db.Encounters.Add(encounter);
        db.SaveChanges();

        db.ChangeTracker.Clear();

        _patientId = patient.Id;
        _encounterId = encounter.Id;
        _prescriberId = prescriber.Id;
    }

    /// <summary>
    /// A pharmacy order of its own for each prescription: <c>OutpatientPrescriptions.PharmacyOrderId</c>
    /// is uniquely indexed, so two prescriptions cannot share one.
    /// </summary>
    private Guid NewPharmacyOrderId()
    {
        var db = _fixture.DbContext;

        var medicationOrder = MedicationOrder.Create(
            _patientId, _encounterId, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            WindowOpened, _prescriberId, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        db.SaveChanges();

        var pharmacyOrder = PharmacyOrder.Create(
            medicationOrder.Id, _patientId, _encounterId, "Amoxicillin 500 mg", MedicationRoute.Oral,
            WindowOpened, _clock.UtcNow);
        db.PharmacyOrders.Add(pharmacyOrder);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        return pharmacyOrder.Id;
    }

    private ExpireOutpatientPrescriptionsJob Job() =>
        new(_fixture.DbContext, _clock, NullLogger<ExpireOutpatientPrescriptionsJob>.Instance);

    private OutpatientPrescription Seed(DateOnly validUntil, Action<OutpatientPrescription>? then = null)
    {
        var prescription = OutpatientPrescription.Create(
            NewPharmacyOrderId(), _patientId, null, WindowOpened, validUntil, quantityPerFill: 30m, refillsAllowed: 2);

        then?.Invoke(prescription);

        _fixture.DbContext.OutpatientPrescriptions.Add(prescription);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return prescription;
    }

    private OutpatientPrescription Stored(Guid id) =>
        _fixture.DbContext.OutpatientPrescriptions.AsNoTracking().Single(p => p.Id == id);

    // ---- (a) the sweep -----------------------------------------------------------------------------

    [Fact]
    public async Task APrescriptionPastItsWindow_BecomesExpired()
    {
        var closed = Seed(WindowClosed);

        var swept = await Job().RunAsync(CancellationToken.None);

        Assert.Equal(1, swept);
        Assert.Equal(OutpatientPrescriptionStatus.Expired, Stored(closed.Id).Status);
    }

    [Fact]
    public async Task APrescriptionStillInsideItsWindow_IsLeftAlone()
    {
        // The control: without it, a sweep that expired everything would pass the test above.
        var open = Seed(StillOpen);

        Assert.Equal(0, await Job().RunAsync(CancellationToken.None));
        Assert.Equal(OutpatientPrescriptionStatus.Active, Stored(open.Id).Status);
    }

    [Fact]
    public async Task APrescriptionExpiringToday_IsLeftAlone()
    {
        // The boundary, and it matches the refill gate's `today > validUntil`: a prescription is valid
        // through the whole of its last day.
        var lastDay = Seed(DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime));

        Assert.Equal(0, await Job().RunAsync(CancellationToken.None));
        Assert.Equal(OutpatientPrescriptionStatus.Active, Stored(lastDay.Id).Status);
    }

    // ---- (b) the user-visible defect: it leaves the list --------------------------------------------

    [Fact]
    public async Task OnceExpired_ItLeavesTheActivePrescriptionsList()
    {
        // The defect a pharmacist actually saw. Asserted against the list, not just the status.
        var closed = Seed(WindowClosed);
        var open = Seed(StillOpen);

        // The count does not move across the sweep, and that is the read-side bound doing its job: the
        // closed-window prescription was already excluded before the job ran. What the SWEEP changes is
        // the stored status, asserted below -- the two halves are deliberately separate.
        Assert.Equal(open.Id, Assert.Single(await OpenListAsync()).Id);
        Assert.Equal(OutpatientPrescriptionStatus.Active, Stored(closed.Id).Status);

        await Job().RunAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var remaining = await OpenListAsync();

        Assert.Equal(open.Id, Assert.Single(remaining).Id);
        Assert.DoesNotContain(remaining, p => p.Id == closed.Id);
        Assert.Equal(OutpatientPrescriptionStatus.Expired, Stored(closed.Id).Status);
    }

    [Fact]
    public async Task EvenBeforeTheSweepRuns_AClosedWindowIsNotListedAsOpen()
    {
        // The read-side half. The sweep is daily, so between runs a prescription whose window closed at
        // midnight still reads Active -- and would be listed as fillable until the job fired.
        var closed = Seed(WindowClosed);

        var listed = await OpenListAsync();

        Assert.Empty(listed);
        Assert.Equal(OutpatientPrescriptionStatus.Active, Stored(closed.Id).Status);
    }

    // ---- (c) idempotence and the statuses it must not touch -----------------------------------------

    [Fact]
    public async Task RunningTheSweepTwice_ChangesNothingTheSecondTime()
    {
        Seed(WindowClosed);

        Assert.Equal(1, await Job().RunAsync(CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(0, await Job().RunAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ACancelledOrCompletedPrescription_IsNeverTouched()
    {
        var cancelled = Seed(WindowClosed, p => p.Cancel());
        var completed = Seed(WindowClosed, p =>
        {
            // Fill it out: RecordFill drives the status to Completed once no fills remain.
            for (var i = 0; i < 3; i++)
                p.RecordFill(new DateTimeOffset(2026, 6, 2, 9, 0, 0, TimeSpan.Zero));
        });

        Assert.Equal(0, await Job().RunAsync(CancellationToken.None));

        Assert.Equal(OutpatientPrescriptionStatus.Cancelled, Stored(cancelled.Id).Status);
        Assert.Equal(OutpatientPrescriptionStatus.Completed, Stored(completed.Id).Status);
    }

    // ---- (d) the regression guard the task asked for -------------------------------------------------

    [Fact]
    public void TheRefillDecisionIsStillDateDerived_NotStatusDerived()
    {
        // The guard against a later change making the status the gate. A prescription past its window is
        // refused as Expired EVEN THOUGH its status is still Active -- which is exactly the state every
        // such prescription is in between the window closing and the sweep running.
        var reason = OutpatientRefillRules.Evaluate(
            status: OutpatientPrescriptionStatus.Active,
            validFrom: WindowOpened,
            validUntil: WindowClosed,
            fillsRemaining: 2,
            lastFilledAt: null,
            daysSupply: 30,
            tolerancePercent: 20,
            now: new DateTimeOffset(2026, 6, 20, 8, 0, 0, TimeSpan.Zero),
            hasRecentDuplicateElsewhere: false);

        Assert.Equal(RefillBlockReason.Expired, reason);
    }

    private async Task<IReadOnlyList<OutpatientPrescriptionDto>> OpenListAsync()
    {
        var result = await new OutpatientPrescriptionsQueryHandler(
                _fixture.DbContext, new OutpatientDispensingPolicyResolver(_fixture.DbContext), _clock)
            .Handle(new OutpatientPrescriptionsQuery(PatientId: _patientId, OpenOnly: true), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        return result.Value;
    }

    public void Dispose() => _fixture.Dispose();
}
