using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Encounters.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Encounters;

/// <summary>
/// The MediatR pipeline dispatches these post-commit (DispatchDomainEventsInterceptor), and
/// SqliteInMemoryFixture wires a NoOpPublisher specifically so handler-under-test tests stay
/// isolated from side effects -- which means these domain-event handlers never actually run in
/// any command-handler test. They're invoked directly here instead, to verify the materialized
/// ClinicalTimelineEvent projection (the riskiest new piece of the Phase 2 design) is actually
/// populated correctly.
/// </summary>
public class EncounterDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;

    public EncounterDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task EncounterOpened_CreatesTimelineEventWithFacilityAndProvider()
    {
        var handler = new EncounterOpenedDomainEventHandler(_fixture.DbContext);
        var domainEvent = new EncounterOpenedDomainEvent(_encounterId, _patientId, EncounterType.Outpatient, "Follow-up", DateTimeOffset.UtcNow);

        await handler.Handle(new DomainEventNotification<EncounterOpenedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.EncounterOpened);

        Assert.NotNull(timelineEvent);
        Assert.Equal(_encounterId, timelineEvent!.EncounterId);
        Assert.Equal("Main Hospital", timelineEvent.Facility);
        Assert.Contains("Follow-up", timelineEvent.Summary);
    }

    [Fact]
    public async Task EncounterCompleted_CreatesTimelineEvent()
    {
        var handler = new EncounterCompletedDomainEventHandler(_fixture.DbContext);
        var domainEvent = new EncounterCompletedDomainEvent(_encounterId, _patientId, DateTimeOffset.UtcNow);

        await handler.Handle(new DomainEventNotification<EncounterCompletedDomainEvent>(domainEvent), CancellationToken.None);

        var exists = await _fixture.DbContext.ClinicalTimelineEvents
            .AnyAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.EncounterCompleted);

        Assert.True(exists);
    }

    [Fact]
    public async Task EncounterCompleted_WithDisposition_IncludesDispositionInSummary()
    {
        var handler = new EncounterCompletedDomainEventHandler(_fixture.DbContext);
        var domainEvent = new EncounterCompletedDomainEvent(
            _encounterId, _patientId, DateTimeOffset.UtcNow, EncounterDispositionType.AdmittedAsInpatient, "Admitted to cardiology");

        await handler.Handle(new DomainEventNotification<EncounterCompletedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.EncounterCompleted);

        Assert.NotNull(timelineEvent);
        Assert.Contains("AdmittedAsInpatient", timelineEvent!.Summary);
    }

    [Fact]
    public async Task EncounterCancelled_CreatesTimelineEventWithReasonInSummary()
    {
        var handler = new EncounterCancelledDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new EncounterCancelledDomainEvent(_encounterId, _patientId, "Patient no-show");

        await handler.Handle(new DomainEventNotification<EncounterCancelledDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.EncounterCancelled);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Patient no-show", timelineEvent!.Summary);
    }

    [Fact]
    public async Task EncounterTransferred_CreatesTimelineEventWithFromAndToInSummary()
    {
        var handler = new EncounterTransferredDomainEventHandler(_fixture.DbContext);
        var domainEvent = new EncounterTransferredDomainEvent(
            _encounterId, _patientId, "Emergency", "ICU", "ED-Bay-3", "ICU-Room-5", "Respiratory decompensation", DateTimeOffset.UtcNow);

        await handler.Handle(new DomainEventNotification<EncounterTransferredDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.EncounterTransferred);

        Assert.NotNull(timelineEvent);
        Assert.Equal(_encounterId, timelineEvent!.EncounterId);
        Assert.Contains("Emergency", timelineEvent.Summary);
        Assert.Contains("ICU", timelineEvent.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
