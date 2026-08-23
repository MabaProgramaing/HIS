using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.MedicationReconciliations.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.MedicationReconciliations;

public class MedicationReconciliationDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _reconciliationId;

    public MedicationReconciliationDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var clinician = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(clinician);

        var medicationOrder = MedicationOrder.Create(
            _patientId, encounter.Id, "Amoxicillin", "500mg", MedicationRoute.Oral, "Three times daily",
            new DateOnly(2026, 1, 1), clinician.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);

        var reconciliation = MedicationReconciliation.Create(
            _patientId, encounter.Id, medicationOrder.Id, MedicationTransitionType.Admission,
            MedicationReconciliationClassification.Continue, clinician.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.MedicationReconciliations.Add(reconciliation);
        _reconciliationId = reconciliation.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Performed_CreatesTimelineEvent()
    {
        var handler = new MedicationReconciliationPerformedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new MedicationReconciliationPerformedDomainEvent(
            _reconciliationId, _patientId, MedicationTransitionType.Admission, MedicationReconciliationClassification.Continue);

        await handler.Handle(new DomainEventNotification<MedicationReconciliationPerformedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.MedicationReconciliationPerformed);

        Assert.NotNull(timelineEvent);
    }

    public void Dispose() => _fixture.Dispose();
}
