using GreenLand.Application.Features.Emr.Interoperability.Queries.GetMedicationRequestFhir;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Interoperability;

public class GetMedicationRequestFhirQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WithExistingOrder_MapsCoreFields()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var prescriber = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Khalil"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(prescriber);

        var order = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500mg", MedicationRoute.Oral, "Three times daily",
            DateOnly.FromDateTime(DateTime.UtcNow), prescriber.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(order);
        _fixture.DbContext.SaveChanges();

        var handler = new GetMedicationRequestFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetMedicationRequestFhirQuery(order.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("MedicationRequest", result.Value.ResourceType);
        Assert.Equal("active", result.Value.Status);
        Assert.Equal("order", result.Value.Intent);
        Assert.Equal("Amoxicillin", result.Value.MedicationCodeableConcept.Text);
        Assert.Equal($"Practitioner/{prescriber.Id}", result.Value.Requester.Reference);
        Assert.Contains("500mg", result.Value.DosageInstruction[0].Text);
    }

    [Fact]
    public async Task Handle_WithUnknownOrder_ReturnsNotFound()
    {
        var handler = new GetMedicationRequestFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());
        var result = await handler.Handle(new GetMedicationRequestFhirQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationOrder.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
