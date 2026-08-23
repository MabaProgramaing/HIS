using GreenLand.Application.Features.Emr.Encounters.Commands.CompleteEncounter;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Encounters;

public class CompleteEncounterCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _encounterId;

    public CompleteEncounterCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithInProgressEncounter_CompletesIt()
    {
        var handler = new CompleteEncounterCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());

        var result = await handler.Handle(new CompleteEncounterCommand(_encounterId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var encounter = await _fixture.DbContext.Encounters.FindAsync(_encounterId);
        Assert.Equal(EncounterStatus.Completed, encounter!.Status);
    }

    [Fact]
    public async Task Handle_CalledTwice_SecondCallFailsConflict()
    {
        var handler = new CompleteEncounterCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());

        await handler.Handle(new CompleteEncounterCommand(_encounterId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new CompleteEncounterCommand(_encounterId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.InvalidStatus", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithDisposition_PersistsIt()
    {
        var handler = new CompleteEncounterCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());

        var result = await handler.Handle(
            new CompleteEncounterCommand(_encounterId, EncounterDispositionType.AdmittedAsInpatient, "Admitted to cardiology"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var encounter = await _fixture.DbContext.Encounters.FindAsync(_encounterId);
        Assert.Equal(EncounterDispositionType.AdmittedAsInpatient, encounter!.Disposition);
        Assert.Equal("Admitted to cardiology", encounter.DispositionNotes);
    }

    [Fact]
    public async Task Handle_WithUnknownEncounter_FailsNotFound()
    {
        var handler = new CompleteEncounterCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());

        var result = await handler.Handle(new CompleteEncounterCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
