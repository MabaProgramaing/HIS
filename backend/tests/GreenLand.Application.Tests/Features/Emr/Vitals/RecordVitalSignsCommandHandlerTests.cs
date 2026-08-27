using GreenLand.Application.Features.Emr.Vitals.Commands.RecordVitalSigns;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Vitals;

public class RecordVitalSignsCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _recorderId;

    public RecordVitalSignsCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var recorder = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(recorder);
        _recorderId = recorder.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_RecordsVitalSigns()
    {
        var currentUser = new FakeCurrentUserService { UserId = _recorderId };
        var handler = new RecordVitalSignsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordVitalSignsCommand(_patientId, _encounterId, 37.0m, 120, 80, 72, 16, 98m, 70m, 175m, 2, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var vitalSigns = await _fixture.DbContext.VitalSigns.FindAsync(result.Value);
        Assert.NotNull(vitalSigns);
        Assert.Equal(72, vitalSigns!.HeartRate);
        Assert.Equal(_recorderId, vitalSigns.RecordedBy);
    }

    [Fact]
    public async Task Handle_WithEncounterBelongingToDifferentPatient_FailsValidation()
    {
        var otherPatient = Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var currentUser = new FakeCurrentUserService { UserId = _recorderId };
        var handler = new RecordVitalSignsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordVitalSignsCommand(otherPatient.Id, _encounterId, 37.0m, null, null, null, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("VitalSigns.InvalidEncounter", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
