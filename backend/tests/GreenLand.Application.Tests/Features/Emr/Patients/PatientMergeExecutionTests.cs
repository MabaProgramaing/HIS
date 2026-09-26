using GreenLand.Application.Features.Emr.Patients;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

/// <summary>
/// Physical merge execution (spec §3). What matters: every clinical record actually moves, the
/// receipt says what moved, the duplicate chart survives deactivated with a pointer, and nothing
/// executes without an approval.
/// </summary>
public class PatientMergeExecutionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Patient _duplicate;
    private readonly Patient _survivor;
    private readonly AppUser _requester;
    private readonly AppUser _reviewer;

    public PatientMergeExecutionTests()
    {
        _duplicate = Patient.Create(PersonName.Create("Ahmad", "Khalil"), new DateOnly(1970, 2, 2), BiologicalSex.Male);
        _survivor = Patient.Create(PersonName.Create("Ahmed", "Khalil"), new DateOnly(1970, 2, 2), BiologicalSex.Male);
        _requester = AppUser.Create("clerk", "hash", PersonName.Create("Reem", "Said"), ContactInfo.Create("reem@example.com"));
        _reviewer = AppUser.Create("him", "hash", PersonName.Create("Omar", "Zaid"), ContactInfo.Create("omar@example.com"));

        _fixture.DbContext.Patients.AddRange(_duplicate, _survivor);
        _fixture.DbContext.AppUsers.AddRange(_requester, _reviewer);

        var encounter = Encounter.Create(_duplicate.Id, EncounterType.Outpatient, "Clinic visit", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _fixture.DbContext.Allergies.Add(Allergy.Create(
            _duplicate.Id, AllergyCategory.Medication, "Penicillin", "Rash", AllergySeverity.Moderate,
            AllergyCriticality.Low, AllergyVerificationStatus.Confirmed, _requester.Id, DateTimeOffset.UtcNow));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task AnApprovedMergeMovesEveryRecordAndDeactivatesTheDuplicate()
    {
        var merge = PatientMergeRequest.Create(_duplicate.Id, _survivor.Id, "Same person, two MRNs", _requester.Id, DateTimeOffset.UtcNow);
        merge.Approve(_reviewer.Id, DateTimeOffset.UtcNow, "Verified via national id");
        _fixture.DbContext.PatientMergeRequests.Add(merge);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser.UserId = _reviewer.Id;

        var handler = new ExecutePatientMergeCommandHandler(
            _fixture.DbContext, _fixture.UnitOfWork, new PatientMergeExecutor(_fixture.DbContext), _currentUser, _clock);

        var result = await handler.Handle(new ExecutePatientMergeCommand(merge.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("Encounter", result.Value);
        Assert.Contains("Allergy", result.Value);

        _fixture.DbContext.ChangeTracker.Clear();

        // The records now live on the survivor…
        Assert.Equal(_survivor.Id, (await _fixture.DbContext.Encounters.SingleAsync()).PatientId);
        Assert.Equal(_survivor.Id, (await _fixture.DbContext.Allergies.SingleAsync()).PatientId);

        // …and the duplicate chart survives, deactivated, pointing at it.
        var duplicate = await _fixture.DbContext.Patients.SingleAsync(p => p.Id == _duplicate.Id);
        Assert.False(duplicate.IsActive);
        Assert.Equal(_survivor.Id, duplicate.MergedIntoPatientId);

        var executed = await _fixture.DbContext.PatientMergeRequests.SingleAsync();
        Assert.Equal(PatientMergeStatus.Executed, executed.Status);
    }

    [Fact]
    public async Task AnUnapprovedMergeDoesNotExecute()
    {
        var merge = PatientMergeRequest.Create(_duplicate.Id, _survivor.Id, "Same person", _requester.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.PatientMergeRequests.Add(merge);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser.UserId = _reviewer.Id;

        var handler = new ExecutePatientMergeCommandHandler(
            _fixture.DbContext, _fixture.UnitOfWork, new PatientMergeExecutor(_fixture.DbContext), _currentUser, _clock);

        var result = await handler.Handle(new ExecutePatientMergeCommand(merge.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(_duplicate.Id, (await _fixture.DbContext.Encounters.SingleAsync()).PatientId);
    }

    public void Dispose() => _fixture.Dispose();
}
