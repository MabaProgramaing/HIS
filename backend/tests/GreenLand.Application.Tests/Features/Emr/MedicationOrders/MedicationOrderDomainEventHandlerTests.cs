using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.MedicationOrders.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.MedicationOrders;

public class MedicationOrderDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _orderId;

    public MedicationOrderDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var prescriber = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(prescriber);

        var order = MedicationOrder.Create(
            _patientId, _encounterId, "Amoxicillin", "500mg", MedicationRoute.Oral, "Three times daily",
            new DateOnly(2026, 1, 1), prescriber.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(order);
        _orderId = order.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Prescribed_CreatesTimelineEvent()
    {
        var handler = new MedicationOrderPrescribedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new MedicationOrderPrescribedDomainEvent(_orderId, _patientId, _encounterId, "Amoxicillin");

        await handler.Handle(new DomainEventNotification<MedicationOrderPrescribedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.MedicationPrescribed);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Amoxicillin", timelineEvent!.Summary);
    }

    [Fact]
    public async Task StatusChanged_CreatesTimelineEvent()
    {
        var handler = new MedicationOrderStatusChangedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new MedicationOrderStatusChangedDomainEvent(_orderId, _patientId, MedicationOrderStatus.Active, MedicationOrderStatus.OnHold);

        await handler.Handle(new DomainEventNotification<MedicationOrderStatusChangedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.MedicationStatusChanged);

        Assert.NotNull(timelineEvent);
    }

    public void Dispose() => _fixture.Dispose();
}
