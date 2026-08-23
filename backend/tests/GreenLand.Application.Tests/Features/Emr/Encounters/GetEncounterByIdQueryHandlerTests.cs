using GreenLand.Application.Features.Emr.Encounters.Queries.GetEncounterById;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Encounters;

public class GetEncounterByIdQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WithExistingEncounter_ReturnsDto()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetEncounterByIdQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetEncounterByIdQuery(encounter.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Follow-up", result.Value.Reason);
        Assert.Equal("InProgress", result.Value.Status);
    }

    [Fact]
    public async Task Handle_WithUnknownEncounter_FailsNotFound()
    {
        var handler = new GetEncounterByIdQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetEncounterByIdQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
