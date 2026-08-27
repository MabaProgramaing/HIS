using GreenLand.Application.Features.Emr.IntakeOutputRecords.Commands.RecordIntakeOutput;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.IntakeOutputRecords;

public class RecordIntakeOutputCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _nurseId;

    public RecordIntakeOutputCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var nurse = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(nurse);
        _nurseId = nurse.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_RecordsIntakeOutput()
    {
        var currentUser = new FakeCurrentUserService { UserId = _nurseId };
        var handler = new RecordIntakeOutputCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordIntakeOutputCommand(_patientId, _encounterId, IntakeOutputType.Intake, "Oral", 250m, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var record = await _fixture.DbContext.IntakeOutputRecords.FindAsync(result.Value);
        Assert.NotNull(record);
        Assert.Equal(250m, record!.AmountMl);
    }

    [Fact]
    public async Task Handle_WithEncounterBelongingToDifferentPatient_FailsValidation()
    {
        var otherPatient = Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var currentUser = new FakeCurrentUserService { UserId = _nurseId };
        var handler = new RecordIntakeOutputCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordIntakeOutputCommand(otherPatient.Id, _encounterId, IntakeOutputType.Output, "Urine", 100m, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("IntakeOutputRecord.InvalidEncounter", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
