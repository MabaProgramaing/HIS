using GreenLand.Application.Features.Hr.RawAttendance.Commands.IngestDevicePunches;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.RawAttendance;

/// <summary>
/// What a replayed punch batch does to attendance (HIS-192).
///
/// <para>
/// <b>The question this file had to answer before anything could be fixed</b> was whether a duplicated raw
/// punch changes a computed attendance record. It does not, and the reason is the pairing rule in
/// <see cref="AttendanceCalculator"/>: a day is the <i>earliest</i> check-in and the <i>latest</i> check-out
/// in the window, and worked time is the distance between those two instants -- not a sum of in/out
/// intervals. A duplicate has the same instant as the punch it duplicates, so it collapses.
/// </para>
///
/// <para>
/// <b>That makes <c>ImportBatchId</c> the live problem rather than the punches.</b> It was accepted on the
/// command, stored on the row and indexed, and <b>read by nothing</b> -- an idempotency key that promises
/// a replay will be refused, in a system that refused nothing. A vendor adapter that re-POSTs a batch whose
/// response it never saw got a second copy of every punch in it, silently. The minutes were right; the raw
/// record -- which is the audit trail, and which the entity's own doc comment calls immutable historical
/// fact -- was not.
/// </para>
///
/// <para>
/// <b>What these tests deliberately do not claim.</b> The refusal is a read-then-write in the handler, so
/// two genuinely simultaneous replays of the same batch could both pass the check. That race is left
/// unclosed on purpose and the reason is the first paragraph: what gets through it is duplicate raw rows,
/// which the pairing rule collapses. The first test is what makes that reasoning falsifiable rather than
/// asserted -- if the calculator ever starts summing intervals, it fails, and the handler check stops being
/// good enough.
/// </para>
/// </summary>
public sealed class DevicePunchReplayTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _employeeId;
    private readonly Guid _deviceId;

    private static readonly DateOnly WorkDate = new(2026, 4, 14);
    private static readonly DateTimeOffset CheckInAt = new(2026, 4, 14, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset CheckOutAt = new(2026, 4, 14, 16, 0, 0, TimeSpan.Zero);

    public DevicePunchReplayTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-REPLAY", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "REPLAY-EMP", PersonName.Create("Test", "Replay"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        // A day shift with no break, so the worked minutes below are exactly the distance between the two
        // punches and a change of even one minute is visible.
        var shift = Shift.Create(
            facility.Id, "DAY", "Day Shift", ShiftType.Morning,
            new TimeOnly(8, 0), new TimeOnly(16, 0), false, 0, 15, 8m, 12m, null, null);

        var assignment = EmployeeShiftAssignment.Open(employee.Id, shift.Id, new DateOnly(2026, 1, 1));

        var device = BiometricDevice.Create(facility.Id, null, "DEV-REPLAY", "Main Entrance", BiometricDeviceType.Fingerprint, "Acme", null, null);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, shift, assignment, device);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
        _deviceId = device.Id;
    }

    private IngestDevicePunchesCommandHandler Handler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

    private IngestDevicePunchesCommand ADayOfPunches(Guid? importBatchId) =>
        new(_deviceId, importBatchId,
        [
            new IngestPunchItem(_employeeId, CheckInAt, PunchType.CheckIn, null, null),
            new IngestPunchItem(_employeeId, CheckOutAt, PunchType.CheckOut, null, null)
        ]);

    private static async Task Succeeds(Task<GreenLand.Application.Common.Models.Result> handling)
    {
        var result = await handling;
        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    /// <summary>
    /// Step 1 of the task, as a test rather than a claim: a duplicated punch changes no computed minute,
    /// because the pairing takes the earliest check-in and the latest check-out. The batch ids differ here
    /// so the duplicate is genuinely recorded -- this measures the calculator, not the new refusal.
    /// </summary>
    [Fact]
    public async Task ADuplicatedPunch_ChangesNoComputedMinute()
    {
        await Succeeds(Handler().Handle(ADayOfPunches(Guid.NewGuid()), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        // Read untracked, and not incidentally: GenericRepository.Update throws when a second instance of
        // the same key is already tracked, so a tracked read here would make the NEXT ingest fail for a
        // reason that has nothing to do with what this test measures.
        var record = _fixture.DbContext.AttendanceRecords.AsNoTracking()
            .Single(r => r.EmployeeId == _employeeId && r.AttendanceDate == WorkDate);
        var minutesBefore = record.WorkingMinutes;

        Assert.Equal(480, minutesBefore);

        await Succeeds(Handler().Handle(ADayOfPunches(Guid.NewGuid()), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        // Both copies are on the ledger -- the duplicate really was recorded, so this is not passing
        // because nothing happened.
        Assert.Equal(4, _fixture.DbContext.RawAttendanceTransactions.Count(t => t.EmployeeId == _employeeId));

        var recalculated = _fixture.DbContext.AttendanceRecords.AsNoTracking()
            .Single(r => r.EmployeeId == _employeeId && r.AttendanceDate == WorkDate);

        Assert.Equal(minutesBefore, recalculated.WorkingMinutes);
        Assert.Equal(CheckInAt, recalculated.CheckInAt);
        Assert.Equal(CheckOutAt, recalculated.CheckOutAt);
    }

    /// <summary>The fix: the stored batch id is now read, so the same batch cannot be ingested twice.</summary>
    [Fact]
    public async Task ReplayingTheSameImportBatch_IsRefused()
    {
        var batchId = Guid.NewGuid();

        await Succeeds(Handler().Handle(ADayOfPunches(batchId), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        var replay = await Handler().Handle(ADayOfPunches(batchId), CancellationToken.None);

        Assert.True(replay.IsFailure);
        Assert.Equal("RawAttendanceTransaction.DuplicateImportBatch", replay.FirstError.Code);
    }

    /// <summary>
    /// A refusal that still wrote the rows would be worse than no refusal, so the count is asserted rather
    /// than inferred from the failed result.
    /// </summary>
    [Fact]
    public async Task ARefusedReplay_RecordsNothing()
    {
        var batchId = Guid.NewGuid();

        await Succeeds(Handler().Handle(ADayOfPunches(batchId), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        await Handler().Handle(ADayOfPunches(batchId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(2, _fixture.DbContext.RawAttendanceTransactions.Count(t => t.EmployeeId == _employeeId));
    }

    /// <summary>
    /// A null batch id claims no idempotency, and refusing it would be refusing a claim nobody made. Both
    /// ingests succeed -- this is the branch the manual and single-punch paths take.
    /// </summary>
    [Fact]
    public async Task IngestsThatClaimNoBatchId_AreNotTreatedAsReplaysOfEachOther()
    {
        await Succeeds(Handler().Handle(ADayOfPunches(null), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        await Succeeds(Handler().Handle(ADayOfPunches(null), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(4, _fixture.DbContext.RawAttendanceTransactions.Count(t => t.EmployeeId == _employeeId));
    }

    /// <summary>A different batch is a different batch, however similar its contents.</summary>
    [Fact]
    public async Task ADifferentBatchIdCarryingTheSamePunches_IsStillAccepted()
    {
        await Succeeds(Handler().Handle(ADayOfPunches(Guid.NewGuid()), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        await Succeeds(Handler().Handle(ADayOfPunches(Guid.NewGuid()), CancellationToken.None));
    }

    public void Dispose() => _fixture.Dispose();
}
