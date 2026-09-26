using GreenLand.Application.Features.Emr.Interoperability.Queries.GetConditionFhir;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Interoperability;

public class GetConditionFhirQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WithExistingDiagnosis_MapsCodeFromClinicalCode()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var code = ClinicalCode.Create("http://hl7.org/fhir/sid/icd-10", "J45.909", "Asthma, unspecified");
        var diagnosis = Diagnosis.Create(patient.Id, encounter.Id, code, "Asthma", DiagnosisType.Confirmed, DateTimeOffset.UtcNow);
        _fixture.DbContext.Diagnoses.Add(diagnosis);
        _fixture.DbContext.SaveChanges();

        var handler = new GetConditionFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetConditionFhirQuery(diagnosis.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Condition", result.Value.ResourceType);
        Assert.Equal("active", result.Value.ClinicalStatus.Coding![0].Code);
        Assert.Equal("J45.909", result.Value.Code.Coding![0].Code);
        Assert.Equal("http://hl7.org/fhir/sid/icd-10", result.Value.Code.Coding![0].System);
        Assert.Equal("Asthma", result.Value.Code.Text);
        Assert.Equal("encounter-diagnosis", result.Value.Category[0].Coding![0].Code);
        Assert.Equal($"Encounter/{encounter.Id}", result.Value.Encounter!.Reference);
    }

    [Fact]
    public async Task Handle_WithUnknownDiagnosis_ReturnsNotFound()
    {
        var handler = new GetConditionFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetConditionFhirQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Diagnosis.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
