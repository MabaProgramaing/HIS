using GreenLand.Application.Features.Emr.Interoperability.Queries.GetEncounterFhir;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Interoperability;

public class GetEncounterFhirQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WithExistingEncounter_MapsCoreFields()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Emergency, "Chest pain", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _fixture.DbContext.SaveChanges();

        var handler = new GetEncounterFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetEncounterFhirQuery(encounter.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Encounter", result.Value.ResourceType);
        Assert.Equal("in-progress", result.Value.Status);
        Assert.Equal("EMER", result.Value.Class.Code);
        Assert.Equal($"Patient/{patient.Id}", result.Value.Subject.Reference);
        Assert.Equal("Chest pain", result.Value.ReasonCode[0].Text);
    }

    [Fact]
    public async Task Handle_WithUnknownEncounter_ReturnsNotFound()
    {
        var handler = new GetEncounterFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetEncounterFhirQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Encounter.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
