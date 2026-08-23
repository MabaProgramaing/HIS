using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Diagnoses.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Diagnoses;

public class DiagnosisDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;

    public DiagnosisDomainEventHandlerTests()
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
    public async Task DiagnosisAdded_CreatesTimelineEventLinkedToEncounter()
    {
        var handler = new DiagnosisAddedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new DiagnosisAddedDomainEvent(
            Guid.NewGuid(), _patientId, _encounterId, "Type 2 diabetes mellitus", DiagnosisType.Confirmed);

        await handler.Handle(new DomainEventNotification<DiagnosisAddedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.DiagnosisRecorded);

        Assert.NotNull(timelineEvent);
        Assert.Equal(_encounterId, timelineEvent!.EncounterId);
        Assert.Contains("Type 2 diabetes mellitus", timelineEvent.Summary);
        Assert.Contains("Confirmed", timelineEvent.Summary);
    }

    [Fact]
    public async Task DiagnosisStatusChanged_CreatesTimelineEvent()
    {
        var handler = new DiagnosisStatusChangedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new DiagnosisStatusChangedDomainEvent(
            Guid.NewGuid(), _patientId, _encounterId, DiagnosisStatus.Active, DiagnosisStatus.RuledOut);

        await handler.Handle(new DomainEventNotification<DiagnosisStatusChangedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.DiagnosisStatusChanged);

        Assert.NotNull(timelineEvent);
        Assert.Contains("RuledOut", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
