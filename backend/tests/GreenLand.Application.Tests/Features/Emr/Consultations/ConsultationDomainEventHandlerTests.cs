using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Consultations.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Consultations;

public class ConsultationDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public ConsultationDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task ConsultationRequested_CreatesTimelineEventWithSpecialtyAndQuestionInSummary()
    {
        var handler = new ConsultationRequestedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ConsultationRequestedDomainEvent(Guid.NewGuid(), _patientId, "Infectious Disease", "Recommend antibiotic regimen");

        await handler.Handle(new DomainEventNotification<ConsultationRequestedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ConsultationRequested);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Infectious Disease", timelineEvent!.Summary);
        Assert.Contains("Recommend antibiotic regimen", timelineEvent.Summary);
    }

    [Fact]
    public async Task ConsultationStatusChanged_ToCompleted_IncludesResponseInSummary()
    {
        var handler = new ConsultationStatusChangedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ConsultationStatusChangedDomainEvent(
            Guid.NewGuid(), _patientId, ConsultationStatus.Accepted, ConsultationStatus.Completed, "Switch to meropenem");

        await handler.Handle(new DomainEventNotification<ConsultationStatusChangedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ConsultationStatusChanged);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Switch to meropenem", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
