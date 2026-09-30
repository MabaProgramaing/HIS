using GreenLand.Application.Features.Emr.Interoperability.Queries.GetAllergyIntoleranceFhir;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Interoperability;

public class GetAllergyIntoleranceFhirQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WithExistingAllergy_MapsCoreFields()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var recorder = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Khalil"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(recorder);

        var allergy = Allergy.Create(
            patient.Id, AllergyCategory.Medication, "Penicillin", "Hives", AllergySeverity.Severe,
            AllergyCriticality.High, AllergyVerificationStatus.Confirmed, recorder.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.Allergies.Add(allergy);
        _fixture.DbContext.SaveChanges();

        var handler = new GetAllergyIntoleranceFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetAllergyIntoleranceFhirQuery(allergy.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("AllergyIntolerance", result.Value.ResourceType);
        Assert.Equal("active", result.Value.ClinicalStatus.Coding![0].Code);
        Assert.Equal("confirmed", result.Value.VerificationStatus.Coding![0].Code);
        Assert.Equal("high", result.Value.Criticality);
        Assert.Equal("medication", result.Value.Category[0]);
        Assert.Equal("Penicillin", result.Value.Code.Text);
        Assert.Equal("Hives", result.Value.Reaction[0].Description);
        Assert.Equal("severe", result.Value.Reaction[0].Severity);
    }

    [Fact]
    public async Task Handle_WithUnknownAllergy_ReturnsNotFound()
    {
        var handler = new GetAllergyIntoleranceFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetAllergyIntoleranceFhirQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Allergy.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
