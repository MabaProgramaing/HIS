using GreenLand.Application.Features.Emr.LaboratoryResults.Queries.GetCriticalLabWorklist;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.LaboratoryResults;

public class GetCriticalLabWorklistQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public GetCriticalLabWorklistQueryHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var provider = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var order = ClinicalOrder.Create(
            patient.Id, encounter.Id, OrderType.Laboratory, OrderPriority.Routine, provider.Id, "Panel", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);

        var newerCritical = LaboratoryResult.Create(
            patient.Id, order.Id, LaboratoryDomain.Chemistry, "Potassium",
            resultedAt: new DateTimeOffset(2026, 8, 26, 10, 0, 0, TimeSpan.Zero), numericResult: 6.8m, unit: "mmol/L", criticalFlag: true);
        var olderCritical = LaboratoryResult.Create(
            patient.Id, order.Id, LaboratoryDomain.Hematology, "Hemoglobin",
            resultedAt: new DateTimeOffset(2026, 8, 25, 10, 0, 0, TimeSpan.Zero), numericResult: 5.1m, unit: "g/dL", criticalFlag: true);
        var acknowledgedCritical = LaboratoryResult.Create(
            patient.Id, order.Id, LaboratoryDomain.Chemistry, "Sodium", criticalFlag: true);
        acknowledgedCritical.AcknowledgeCritical(provider.Id, DateTimeOffset.UtcNow);
        var normalResult = LaboratoryResult.Create(patient.Id, order.Id, LaboratoryDomain.Hematology, "WBC");

        _fixture.DbContext.LaboratoryResults.AddRange(newerCritical, olderCritical, acknowledgedCritical, normalResult);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ListsOnlyUnacknowledgedCriticalsOldestFirstWithPatientIdentity()
    {
        var handler = new GetCriticalLabWorklistQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetCriticalLabWorklistQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Hemoglobin", result.Value[0].TestName);
        Assert.Equal("Potassium", result.Value[1].TestName);
        Assert.Equal("Amina", result.Value[0].PatientFirstName);
        Assert.Equal("Haddad", result.Value[0].PatientLastName);
        Assert.False(string.IsNullOrEmpty(result.Value[0].Mrn));
    }

    public void Dispose() => _fixture.Dispose();
}
