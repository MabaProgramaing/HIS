using GreenLand.Application.Features.Emr.Interoperability.Queries.GetPatientFhir;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Interoperability;

public class GetPatientFhirQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WithExistingPatient_MapsCoreFields()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();

        var handler = new GetPatientFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetPatientFhirQuery(patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Patient", result.Value.ResourceType);
        Assert.Equal(patient.Id.ToString(), result.Value.Id);
        Assert.Equal("female", result.Value.Gender);
        Assert.Equal("1990-01-01", result.Value.BirthDate);
        Assert.Equal("Haddad", result.Value.Name[0].Family);
        Assert.Contains("Amina", result.Value.Name[0].Given!);
        Assert.Contains(result.Value.Identifier, i => i.System == "urn:greenland-his:mrn" && i.Value == patient.Mrn);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_ReturnsNotFound()
    {
        var handler = new GetPatientFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetPatientFhirQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
