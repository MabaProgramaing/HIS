using GreenLand.Application.Features.Emr.Dashboard.Queries.GetEmrDashboard;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Dashboard;

public class GetEmrDashboardQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public GetEmrDashboardQueryHandlerTests()
    {
        var activePatient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        var inactivePatient = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 5, 5), BiologicalSex.Male);
        inactivePatient.Deactivate();
        _fixture.DbContext.Patients.AddRange(activePatient, inactivePatient);

        var provider = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        // One in-progress encounter started today, one completed encounter from last week.
        var openEncounter = Encounter.Create(activePatient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow);
        var oldEncounter = Encounter.Create(
            activePatient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow.AddDays(-7));
        oldEncounter.Complete(DateTimeOffset.UtcNow.AddDays(-7).AddHours(1));
        _fixture.DbContext.Encounters.AddRange(openEncounter, oldEncounter);

        var order = ClinicalOrder.Create(
            activePatient.Id, openEncounter.Id, OrderType.Laboratory, OrderPriority.Routine, provider.Id, "CBC", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);

        // One unacknowledged critical lab, one non-critical lab.
        _fixture.DbContext.LaboratoryResults.Add(
            LaboratoryResult.Create(activePatient.Id, order.Id, LaboratoryDomain.Hematology, "Hemoglobin", criticalFlag: true));
        _fixture.DbContext.LaboratoryResults.Add(
            LaboratoryResult.Create(activePatient.Id, order.Id, LaboratoryDomain.Hematology, "WBC"));

        // One active alert, one acknowledged alert.
        var activeAlert = ClinicalAlert.Create(
            activePatient.Id, ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical, "Penicillin allergy on file.", "AllergyRule", 1);
        var acknowledgedAlert = ClinicalAlert.Create(
            activePatient.Id, ClinicalAlertType.DuplicateOrder, ClinicalAlertSeverity.Info, "Duplicate order.", "DuplicateRule", 1);
        acknowledgedAlert.Acknowledge(provider.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalAlerts.AddRange(activeAlert, acknowledgedAlert);

        // One pending referral, one accepted referral.
        var pendingReferral = Referral.Create(
            activePatient.Id, openEncounter.Id, provider.Id, "Cardiology", "Murmur", OrderPriority.Routine,
            ReferralType.Internal, ReferralDirection.Outgoing, DateTimeOffset.UtcNow);
        var acceptedReferral = Referral.Create(
            activePatient.Id, openEncounter.Id, provider.Id, "Nephrology", "CKD staging", OrderPriority.Routine,
            ReferralType.Internal, ReferralDirection.Outgoing, DateTimeOffset.UtcNow);
        acceptedReferral.Accept(provider.Id);
        _fixture.DbContext.Referrals.AddRange(pendingReferral, acceptedReferral);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_CountsOnlyTheOperationallyOpenItems()
    {
        var handler = new GetEmrDashboardQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetEmrDashboardQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.TotalActivePatients);
        Assert.Equal(1, result.Value.EncountersInProgress);
        Assert.Equal(1, result.Value.EncountersStartedToday);
        Assert.Equal(1, result.Value.UnacknowledgedCriticalLabs);
        Assert.Equal(1, result.Value.ActiveClinicalAlerts);
        Assert.Equal(1, result.Value.PendingReferrals);
    }

    public void Dispose() => _fixture.Dispose();
}
