using GreenLand.Application.Features.Emr.Patients.Commands.ClassifyPatientConfidentiality;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class ClassifyPatientConfidentialityCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WithExistingPatient_ChangesConfidentialityLevel()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ClassifyPatientConfidentialityCommandHandler(_fixture.UnitOfWork);
        var result = await handler.Handle(new ClassifyPatientConfidentialityCommand(patient.Id, PatientConfidentialityLevel.Sensitive), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.Patients.FindAsync(patient.Id);
        Assert.Equal(PatientConfidentialityLevel.Sensitive, updated!.ConfidentialityLevel);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var handler = new ClassifyPatientConfidentialityCommandHandler(_fixture.UnitOfWork);
        var result = await handler.Handle(new ClassifyPatientConfidentialityCommand(Guid.NewGuid(), PatientConfidentialityLevel.Sensitive), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
