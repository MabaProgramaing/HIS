using GreenLand.Application.Features.Emr.Encounters.Commands.OpenEncounter;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Encounters;

public class OpenEncounterCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public OpenEncounterCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithExistingPatient_OpensEncounter()
    {
        var handler = new OpenEncounterCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

        var command = new OpenEncounterCommand(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var encounter = await _fixture.DbContext.Encounters.FindAsync(result.Value);
        Assert.NotNull(encounter);
        Assert.Equal(EncounterStatus.InProgress, encounter!.Status);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var handler = new OpenEncounterCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

        var command = new OpenEncounterCommand(Guid.NewGuid(), EncounterType.Outpatient, "Follow-up", "Main Hospital", null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
