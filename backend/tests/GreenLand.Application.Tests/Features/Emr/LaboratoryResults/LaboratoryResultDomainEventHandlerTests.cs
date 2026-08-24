using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.LaboratoryResults.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.LaboratoryResults;

public class LaboratoryResultDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _resultId;

    public LaboratoryResultDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var order = ClinicalOrder.Create(_patientId, encounter.Id, OrderType.Laboratory, OrderPriority.Routine, provider.Id, "Rule out infection", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);

        var result = LaboratoryResult.Create(_patientId, order.Id, LaboratoryDomain.Chemistry, "Glucose", numericResult: 95m);
        _fixture.DbContext.LaboratoryResults.Add(result);
        _resultId = result.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Recorded_CreatesTimelineEvent()
    {
        var handler = new LaboratoryResultRecordedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new LaboratoryResultRecordedDomainEvent(_resultId, _patientId, "Glucose", false);

        await handler.Handle(new DomainEventNotification<LaboratoryResultRecordedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.LaboratoryResultRecorded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Glucose", timelineEvent!.Summary);
    }

    [Fact]
    public async Task CriticalAcknowledged_CreatesTimelineEvent()
    {
        var handler = new CriticalLabResultAcknowledgedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new CriticalLabResultAcknowledgedDomainEvent(_resultId, _patientId, "Potassium");

        await handler.Handle(new DomainEventNotification<CriticalLabResultAcknowledgedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.CriticalLabResultAcknowledged);

        Assert.NotNull(timelineEvent);
    }

    public void Dispose() => _fixture.Dispose();
}
