using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.AnatomicalFindings.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.AnatomicalFindings;

/// <summary>
/// Invoked directly, not via the pipeline — SqliteInMemoryFixture wires a NoOpPublisher so
/// domain-event handlers never actually run in command-handler tests. Same rationale as the
/// Phase 2 Encounter/Problem/Diagnosis domain-event handler tests.
/// </summary>
public class AnatomicalFindingDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _findingId;

    public AnatomicalFindingDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var knee = AnatomicalStructure.Create("knee", "Knee", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true);
        _fixture.DbContext.AnatomicalStructures.Add(knee);

        var finding = AnatomicalFinding.Create(
            _patientId, knee.Id, Laterality.Right, FindingCategory.Injury, "ACL tear suspicion",
            "Severe pain after a fall", FindingSeverity.Severe, FindingVerificationStatus.Unconfirmed);
        _fixture.DbContext.AnatomicalFindings.Add(finding);
        _findingId = finding.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Recorded_CreatesTimelineEvent()
    {
        var handler = new AnatomicalFindingRecordedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new AnatomicalFindingRecordedDomainEvent(_findingId, _patientId, "ACL tear suspicion");

        await handler.Handle(new DomainEventNotification<AnatomicalFindingRecordedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.AnatomicalFindingRecorded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("ACL tear suspicion", timelineEvent!.Summary);
    }

    [Fact]
    public async Task StatusChanged_CreatesTimelineEvent()
    {
        var handler = new AnatomicalFindingStatusChangedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new AnatomicalFindingStatusChangedDomainEvent(
            _findingId, _patientId, FindingClinicalStatus.Active, FindingClinicalStatus.Improving);

        await handler.Handle(new DomainEventNotification<AnatomicalFindingStatusChangedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.AnatomicalFindingStatusChanged);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Improving", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
