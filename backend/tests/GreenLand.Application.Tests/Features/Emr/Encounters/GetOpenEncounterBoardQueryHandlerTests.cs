using GreenLand.Application.Features.Emr.Encounters.Queries.GetOpenEncounterBoard;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Encounters;

public class GetOpenEncounterBoardQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public GetOpenEncounterBoardQueryHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var newerOpen = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", new DateTimeOffset(2026, 8, 26, 9, 0, 0, TimeSpan.Zero));
        var olderOpen = Encounter.Create(
            patient.Id, EncounterType.Emergency, "Chest pain", "Main Hospital", new DateTimeOffset(2026, 8, 25, 9, 0, 0, TimeSpan.Zero));
        var completed = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", new DateTimeOffset(2026, 8, 24, 9, 0, 0, TimeSpan.Zero));
        completed.Complete(new DateTimeOffset(2026, 8, 24, 10, 0, 0, TimeSpan.Zero));

        _fixture.DbContext.Encounters.AddRange(newerOpen, olderOpen, completed);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ListsOnlyInProgressEncountersOldestFirstWithPatientIdentity()
    {
        var handler = new GetOpenEncounterBoardQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetOpenEncounterBoardQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Chest pain", result.Value[0].Reason);
        Assert.Equal("Admission", result.Value[1].Reason);
        Assert.Equal("Amina", result.Value[0].PatientFirstName);
        Assert.Equal("Emergency", result.Value[0].EncounterType);
    }

    public void Dispose() => _fixture.Dispose();
}
