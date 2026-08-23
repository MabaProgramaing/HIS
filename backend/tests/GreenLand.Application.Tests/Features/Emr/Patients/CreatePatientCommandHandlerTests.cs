using GreenLand.Application.Features.Emr.Patients.Commands.CreatePatient;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class CreatePatientCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WithValidRequest_CreatesPatient()
    {
        var handler = new CreatePatientCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new CreatePatientCommand(
            "Amina", "Haddad", null, new DateOnly(1990, 1, 1), BiologicalSex.Female,
            null, BloodType.Unknown, "0700000000", "amina@example.com", null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var patient = await _fixture.DbContext.Patients.FindAsync(result.Value);
        Assert.NotNull(patient);
        Assert.StartsWith("MRN-", patient!.Mrn);
    }

    [Fact]
    public async Task Handle_WithDuplicateNationalId_FailsConflict()
    {
        var existing = Patient.Create(
            Domain.ValueObjects.PersonName.Create("Layla", "Salim"), new DateOnly(1985, 1, 1), BiologicalSex.Female,
            nationalId: "9988776655");
        _fixture.DbContext.Patients.Add(existing);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new CreatePatientCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new CreatePatientCommand(
            "Amina", "Haddad", null, new DateOnly(1990, 1, 1), BiologicalSex.Female,
            null, BloodType.Unknown, null, null, null, null, "9988776655");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NationalIdTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
