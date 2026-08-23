using GreenLand.Application.Features.Emr.Diagnoses.Commands.UpdateDiagnosisStatus;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Diagnoses;

public class UpdateDiagnosisStatusCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _diagnosisId;

    public UpdateDiagnosisStatusCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var diagnosis = Diagnosis.Create(
            patient.Id, encounter.Id, ClinicalCode.Create("ICD-11", "5A11", "Type 2 diabetes mellitus"),
            "Type 2 diabetes", DiagnosisType.Working, DateTimeOffset.UtcNow);
        _fixture.DbContext.Diagnoses.Add(diagnosis);
        _diagnosisId = diagnosis.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_UpdatesStatus()
    {
        var handler = new UpdateDiagnosisStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new UpdateDiagnosisStatusCommand(_diagnosisId, DiagnosisStatus.Resolved), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var diagnosis = await _fixture.DbContext.Diagnoses.FindAsync(_diagnosisId);
        Assert.Equal(DiagnosisStatus.Resolved, diagnosis!.Status);
    }

    [Fact]
    public async Task Handle_WithUnknownDiagnosis_FailsNotFound()
    {
        var handler = new UpdateDiagnosisStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new UpdateDiagnosisStatusCommand(Guid.NewGuid(), DiagnosisStatus.RuledOut), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Diagnosis.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
