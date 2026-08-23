using GreenLand.Application.Features.Emr.Encounters.Commands.TransferEncounter;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Encounters;

public class TransferEncounterCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _encounterId;

    public TransferEncounterCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Pneumonia", "Main Hospital", DateTimeOffset.UtcNow,
            department: "Emergency", location: "ED-Bay-3");
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithInProgressEncounter_TransfersIt()
    {
        var handler = new TransferEncounterCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());

        var result = await handler.Handle(
            new TransferEncounterCommand(_encounterId, "ICU", "ICU-Room-5", "Respiratory decompensation"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var encounter = await _fixture.DbContext.Encounters.FindAsync(_encounterId);
        Assert.Equal("ICU", encounter!.Department);
        Assert.Equal("ICU-Room-5", encounter.Location);
    }

    [Fact]
    public async Task Handle_WithNoActualChange_FailsValidation()
    {
        var handler = new TransferEncounterCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());

        var result = await handler.Handle(
            new TransferEncounterCommand(_encounterId, "Emergency", "ED-Bay-3", "reason"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.InvalidTransfer", result.FirstError.Code);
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

        var handler = new TransferEncounterCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());

        var result = await handler.Handle(
            new TransferEncounterCommand(_encounterId, "ICU", "ICU-Room-5", "reason"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.InvalidStatus", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownEncounter_FailsNotFound()
    {
        var handler = new TransferEncounterCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());

        var result = await handler.Handle(
            new TransferEncounterCommand(Guid.NewGuid(), "ICU", "ICU-Room-5", "reason"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
