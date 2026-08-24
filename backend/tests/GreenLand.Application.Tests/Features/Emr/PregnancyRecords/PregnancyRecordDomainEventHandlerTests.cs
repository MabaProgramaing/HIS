using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.PregnancyRecords.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.PregnancyRecords;

public class PregnancyRecordDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public PregnancyRecordDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1995, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task PregnancyRecordCreated_CreatesTimelineEventWithEddInSummary()
    {
        var handler = new PregnancyRecordCreatedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new PregnancyRecordCreatedDomainEvent(Guid.NewGuid(), _patientId, new DateOnly(2027, 3, 15));

        await handler.Handle(new DomainEventNotification<PregnancyRecordCreatedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.PregnancyRecordCreated);

        Assert.NotNull(timelineEvent);
        Assert.Contains("2027-03-15", timelineEvent!.Summary);
    }

    [Fact]
    public async Task PregnancyRecordConcluded_IncludesOutcomeInSummary()
    {
        var handler = new PregnancyRecordConcludedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new PregnancyRecordConcludedDomainEvent(Guid.NewGuid(), _patientId, PregnancyStatus.Delivered, "Live birth, vaginal delivery");

        await handler.Handle(new DomainEventNotification<PregnancyRecordConcludedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.PregnancyRecordConcluded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Live birth, vaginal delivery", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
