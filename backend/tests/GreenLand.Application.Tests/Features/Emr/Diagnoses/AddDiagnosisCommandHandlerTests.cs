using GreenLand.Application.Features.Emr.Diagnoses.Commands.AddDiagnosis;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Diagnoses;

public class AddDiagnosisCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;

    public AddDiagnosisCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _fixture.DbContext.SaveChanges();
        _encounterId = encounter.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_AddsDiagnosis()
    {
        var handler = new AddDiagnosisCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

        var command = new AddDiagnosisCommand(
            _patientId, _encounterId, "ICD-11", "5A11", "Type 2 diabetes mellitus", "Type 2 diabetes",
            DiagnosisType.Confirmed, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var diagnosis = await _fixture.DbContext.Diagnoses.FindAsync(result.Value);
        Assert.NotNull(diagnosis);
        Assert.Equal(DiagnosisStatus.Active, diagnosis!.Status);
    }

    [Fact]
    public async Task Handle_WithEncounterBelongingToDifferentPatient_FailsValidation()
    {
        var otherPatient = Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new AddDiagnosisCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

        var command = new AddDiagnosisCommand(
            otherPatient.Id, _encounterId, "ICD-11", "5A11", "Type 2 diabetes mellitus", "Type 2 diabetes",
            DiagnosisType.Confirmed, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Diagnosis.EncounterPatientMismatch", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
