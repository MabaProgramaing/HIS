using GreenLand.Application.Features.Emr.ClinicalAlerts.Queries.GetActiveAlertWorklist;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalAlerts;

public class GetActiveAlertWorklistQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public GetActiveAlertWorklistQueryHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var provider = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var infoAlert = ClinicalAlert.Create(
            patient.Id, ClinicalAlertType.DuplicateOrder, ClinicalAlertSeverity.Info, "Duplicate order.", "DuplicateRule", 1);
        var criticalAlert = ClinicalAlert.Create(
            patient.Id, ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical, "Penicillin allergy on file.", "AllergyRule", 1);
        var acknowledged = ClinicalAlert.Create(
            patient.Id, ClinicalAlertType.DuplicateOrder, ClinicalAlertSeverity.Warning, "Old duplicate.", "DuplicateRule", 1);
        acknowledged.Acknowledge(provider.Id, DateTimeOffset.UtcNow);

        _fixture.DbContext.ClinicalAlerts.AddRange(infoAlert, criticalAlert, acknowledged);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ListsOnlyActiveAlertsMostSevereFirstWithPatientIdentity()
    {
        var handler = new GetActiveAlertWorklistQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetActiveAlertWorklistQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Critical", result.Value[0].Severity);
        Assert.Equal("Info", result.Value[1].Severity);
        Assert.Equal("Amina", result.Value[0].PatientFirstName);
    }

    public void Dispose() => _fixture.Dispose();
}
