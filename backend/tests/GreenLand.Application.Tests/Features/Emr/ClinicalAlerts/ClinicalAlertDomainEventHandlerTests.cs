using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.ClinicalAlerts.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalAlerts;

public class ClinicalAlertDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public ClinicalAlertDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task ClinicalAlertRaised_CreatesTimelineEventWithSeverityAndMessage()
    {
        var handler = new ClinicalAlertRaisedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ClinicalAlertRaisedDomainEvent(
            Guid.NewGuid(), _patientId, ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical, "Possible allergy match");

        await handler.Handle(new DomainEventNotification<ClinicalAlertRaisedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ClinicalAlertRaised);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Critical", timelineEvent!.Summary);
        Assert.Contains("Possible allergy match", timelineEvent.Summary);
    }

    [Fact]
    public async Task ClinicalAlertResponded_WithOverrideReason_IncludesReasonInSummary()
    {
        var handler = new ClinicalAlertRespondedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ClinicalAlertRespondedDomainEvent(
            Guid.NewGuid(), _patientId, ClinicalAlertStatus.Overridden, "Prescriber confirmed tolerance");

        await handler.Handle(new DomainEventNotification<ClinicalAlertRespondedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ClinicalAlertResponded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Overridden", timelineEvent!.Summary);
        Assert.Contains("Prescriber confirmed tolerance", timelineEvent.Summary);
    }

    [Fact]
    public async Task ClinicalAlertResponded_WithoutOverrideReason_OmitsParentheses()
    {
        var handler = new ClinicalAlertRespondedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ClinicalAlertRespondedDomainEvent(Guid.NewGuid(), _patientId, ClinicalAlertStatus.Acknowledged, null);

        await handler.Handle(new DomainEventNotification<ClinicalAlertRespondedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ClinicalAlertResponded);

        Assert.NotNull(timelineEvent);
        Assert.DoesNotContain("(", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
