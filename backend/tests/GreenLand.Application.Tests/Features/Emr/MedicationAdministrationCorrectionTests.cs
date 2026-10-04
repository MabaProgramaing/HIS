using GreenLand.Application.Features.Emr.MedicationAdministrations.Commands;
using GreenLand.Application.Features.Emr.MedicationAdministrations.Queries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr;

/// <summary>
/// A mis-recorded medication administration has a remedy (HIS-205).
///
/// <para>
/// <b>What was missing.</b> The invariant is right and is not being changed: a recorded outcome is never
/// rewritten, because <c>EnsurePending()</c> refuses any second outcome. <c>CreateCorrection()</c> is the
/// sanctioned alternative — and it had <b>zero call sites</b>, in <c>src</c> and in <c>tests</c>. So a
/// wrong nurse, a wrong time, or a Given recorded against a dose that was actually refused stayed in the
/// clinical record permanently: rewriting correctly forbidden, correcting unreachable.
/// </para>
///
/// <para>
/// <b>What already existed on the other side.</b> <c>MedicationProfileCompletenessFeature</c> walks
/// <c>CorrectsAdministrationId</c> to the root with a <c>visited</c> set against cycles — careful
/// defensive code for a chain nothing in the system could create.
/// </para>
/// </summary>
public class MedicationAdministrationCorrectionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private Guid _patientId;
    private Guid _orderId;
    private Guid _nurseId;
    private Guid _otherNurseId;

    public MedicationAdministrationCorrectionTests()
    {
        var db = _fixture.DbContext;

        var nurse = AppUser.Create("nurse.a", "hash", PersonName.Create("Nadia", "Nurse"), ContactInfo.Create("nadia@example.test"));
        var other = AppUser.Create("nurse.b", "hash", PersonName.Create("Omar", "Nurse"), ContactInfo.Create("omar@example.test"));
        db.AppUsers.AddRange(nurse, other);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);
        db.SaveChanges();

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow);
        db.Encounters.Add(encounter);
        db.SaveChanges();

        var order = MedicationOrder.Create(
            patient.Id, encounter.Id, "Vancomycin", "1 g", MedicationRoute.IV, "BD",
            new DateOnly(2026, 6, 1), nurse.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(order);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _patientId = patient.Id;
        _orderId = order.Id;
        _nurseId = nurse.Id;
        _otherNurseId = other.Id;
        _currentUser.UserId = nurse.Id;
    }

    private CorrectMedicationAdministrationCommandHandler CorrectHandler() => new(_fixture.UnitOfWork);

    private RecordAdministrationGivenCommandHandler GivenHandler() =>
        new(_fixture.UnitOfWork, _currentUser, _clock);

    /// <summary>A slot with a recorded outcome — the only thing that can be corrected.</summary>
    private async Task<Guid> RecordedAdministrationAsync()
    {
        var administration = MedicationAdministration.Create(
            _patientId, _orderId, "Vancomycin", _clock.UtcNow, "1 g", MedicationRoute.IV.ToString());

        _fixture.DbContext.MedicationAdministrations.Add(administration);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var given = await GivenHandler().Handle(
            new RecordAdministrationGivenCommand(administration.Id, "Given on time."), CancellationToken.None);

        Assert.True(given.IsSuccess, given.IsFailure ? $"{given.FirstError.Code}: {given.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return administration.Id;
    }

    private MedicationAdministration Stored(Guid id) =>
        _fixture.DbContext.MedicationAdministrations.AsNoTracking().Single(a => a.Id == id);

    // ---- Acceptance 1 ------------------------------------------------------------------------------

    [Fact]
    public async Task ARecordedAdministrationCanBeCorrected_AndTheOriginalIsUntouched()
    {
        var originalId = await RecordedAdministrationAsync();
        var before = Stored(originalId);

        var result = await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(originalId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var correction = Stored(result.Value);

        Assert.Equal(originalId, correction.CorrectsAdministrationId);
        Assert.Equal(MedicationAdministrationStatus.Scheduled, correction.Status);
        Assert.Equal(before.MedicationOrderId, correction.MedicationOrderId);
        Assert.Equal(before.ScheduledAt, correction.ScheduledAt);

        // The point of a correction being a new row: the record of what was originally charted survives.
        var after = Stored(originalId);
        Assert.Equal(MedicationAdministrationStatus.Given, after.Status);
        Assert.Equal(_nurseId, after.AdministeredBy);
        Assert.Null(after.CorrectsAdministrationId);
    }

    // ---- Acceptance 2: the two-step, asserted rather than assumed -----------------------------------

    [Fact]
    public async Task TheCorrectionCarriesNoOutcome_AndItsOutcomeIsRecordedThroughTheOrdinaryCommand()
    {
        // The deliberate two-step. The correction is a slot, not a verdict: somebody has to say what
        // actually happened, through the same command any other slot uses.
        var originalId = await RecordedAdministrationAsync();
        var correctionId = (await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(originalId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Null(Stored(correctionId).AdministeredBy);

        _currentUser.UserId = _otherNurseId;
        var recorded = await GivenHandler().Handle(
            new RecordAdministrationGivenCommand(correctionId, "Actually given by the night nurse."), CancellationToken.None);

        Assert.True(recorded.IsSuccess, recorded.IsFailure ? $"{recorded.FirstError.Code}: {recorded.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var settled = Stored(correctionId);

        // Attribution follows whoever records the outcome, which is why letting any nurse correct does not
        // let anybody put words in another nurse's mouth.
        Assert.Equal(MedicationAdministrationStatus.Given, settled.Status);
        Assert.Equal(_otherNurseId, settled.AdministeredBy);
    }

    // ---- Acceptance 3: who may correct, and chains --------------------------------------------------

    [Fact]
    public async Task ANurseWhoDidNotRecordTheOriginal_MayCorrectIt()
    {
        // The decision this task had to make. The error is usually found by somebody else, and requiring
        // the original nurse would leave a wrong record wrong whenever they are off shift.
        var originalId = await RecordedAdministrationAsync();

        _currentUser.UserId = _otherNurseId;

        var result = await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(originalId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    [Fact]
    public void CorrectingRequiresTheAdministrationWritePermission()
    {
        // The same grant the other three administration commands use, and the same shape the laboratory
        // sibling uses for its own correction.
        Assert.Equal("emr:mar:write", new CorrectMedicationAdministrationCommand(Guid.NewGuid()).PermissionCode);
    }

    [Fact]
    public async Task ACorrectionThatHasBeenRecorded_CanItselfBeCorrected()
    {
        // Chains are allowed, because the entity documents them as transitive and the profile reader
        // already resolves them to the root. Forbidding them would mean a correction that was itself
        // mis-recorded had no remedy -- this very defect, one link along.
        var originalId = await RecordedAdministrationAsync();
        var firstId = (await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(originalId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        await GivenHandler().Handle(new RecordAdministrationGivenCommand(firstId, "First correction."), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(firstId), CancellationToken.None);

        Assert.True(second.IsSuccess, second.IsFailure ? $"{second.FirstError.Code}: {second.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // Each link points at the row it directly supersedes, which is what the chain walker expects.
        Assert.Equal(firstId, Stored(second.Value).CorrectsAdministrationId);
        Assert.Equal(originalId, Stored(firstId).CorrectsAdministrationId);
    }

    [Fact]
    public async Task ACorrectionWhoseOutcomeIsNotRecordedYet_CannotBeCorrected()
    {
        // The limit on the chain, and it comes from the entity rather than from the handler: a Scheduled
        // row has no recorded outcome to correct.
        var originalId = await RecordedAdministrationAsync();
        var correctionId = (await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(originalId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var again = await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(correctionId), CancellationToken.None);

        Assert.True(again.IsFailure);
        Assert.Equal("MedicationAdministration.InvalidStatus", again.FirstError.Code);
    }

    // ---- The refusals -------------------------------------------------------------------------------

    [Fact]
    public async Task AScheduledAdministration_CannotBeCorrected()
    {
        var administration = MedicationAdministration.Create(
            _patientId, _orderId, "Vancomycin", _clock.UtcNow, "1 g", MedicationRoute.IV.ToString());
        _fixture.DbContext.MedicationAdministrations.Add(administration);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(administration.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationAdministration.InvalidStatus", result.FirstError.Code);
        Assert.Contains("record it instead", result.FirstError.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AnAdministrationThatDoesNotExist_IsNotFound()
    {
        var result = await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationAdministration.NotFound", result.FirstError.Code);
    }

    [Fact]
    public void AnEmptyAdministrationId_IsRefusedByTheValidator()
    {
        var result = new CorrectMedicationAdministrationCommandValidator()
            .Validate(new CorrectMedicationAdministrationCommand(Guid.Empty));

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task TheMarListCarriesTheCorrectionLink_SoTheChartCanTellCurrentFromSuperseded()
    {
        var originalId = await RecordedAdministrationAsync();

        var correction = await CorrectHandler().Handle(
            new CorrectMedicationAdministrationCommand(originalId), CancellationToken.None);
        Assert.True(correction.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var list = await new ListMedicationAdministrationsForPatientQueryHandler(_fixture.DbContext).Handle(
            new ListMedicationAdministrationsForPatientQuery(_patientId), CancellationToken.None);

        Assert.True(list.IsSuccess);
        Assert.Null(list.Value.Single(a => a.Id == originalId).CorrectsAdministrationId);
        Assert.Equal(originalId, list.Value.Single(a => a.Id == correction.Value).CorrectsAdministrationId);
    }

    public void Dispose() => _fixture.Dispose();
}
