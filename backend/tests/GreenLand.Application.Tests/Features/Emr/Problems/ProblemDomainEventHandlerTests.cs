using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Problems.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Problems;

public class ProblemDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public ProblemDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task ProblemAdded_CreatesTimelineEvent()
    {
        var handler = new ProblemAddedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ProblemAddedDomainEvent(Guid.NewGuid(), _patientId, "Hypertension");

        await handler.Handle(new DomainEventNotification<ProblemAddedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ProblemIdentified);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Hypertension", timelineEvent!.Summary);
        Assert.Equal(nameof(Problem), timelineEvent.SourceEntityType);
    }

    [Fact]
    public async Task ProblemStatusChanged_CreatesTimelineEventWithTransitionInSummary()
    {
        var handler = new ProblemStatusChangedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ProblemStatusChangedDomainEvent(Guid.NewGuid(), _patientId, ProblemStatus.Active, ProblemStatus.Resolved);

        await handler.Handle(new DomainEventNotification<ProblemStatusChangedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ProblemStatusChanged);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Active", timelineEvent!.Summary);
        Assert.Contains("Resolved", timelineEvent.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
