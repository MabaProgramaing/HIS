using GreenLand.Application.Features.Emr.Encounters.Commands.CancelEncounter;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Encounters;

public class CancelEncounterCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _encounterId;

    public CancelEncounterCommandHandlerTests()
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
    public async Task Handle_WithInProgressEncounter_CancelsIt()
    {
        var handler = new CancelEncounterCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new CancelEncounterCommand(_encounterId, "Patient no-show"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var encounter = await _fixture.DbContext.Encounters.FindAsync(_encounterId);
        Assert.Equal(EncounterStatus.Cancelled, encounter!.Status);
    }

    [Fact]
    public async Task Handle_AfterCompletion_FailsConflict()
    {
        var repository = _fixture.UnitOfWork.Repository<Encounter>();
        var encounter = await repository.GetByIdAsync(_encounterId);
        encounter!.Complete(DateTimeOffset.UtcNow);
        repository.Update(encounter);
        await _fixture.UnitOfWork.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new CancelEncounterCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new CancelEncounterCommand(_encounterId, "too late"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
