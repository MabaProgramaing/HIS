using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.ClinicalNotes.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalNotes;

/// <summary>
/// Invoked directly, not via the pipeline -- SqliteInMemoryFixture wires a NoOpPublisher so
/// domain-event handlers never actually run in command-handler tests. Same rationale as the
/// Phase 2/4 domain-event handler tests.
/// </summary>
public class ClinicalNoteDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _noteId;

    public ClinicalNoteDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var author = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(author);

        var note = ClinicalNote.Create(
            _patientId, _encounterId, ClinicalNoteType.ProgressNote, "Progress Note", "Patient stable.", author.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalNotes.Add(note);
        _noteId = note.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Signed_CreatesTimelineEvent()
    {
        var handler = new ClinicalNoteSignedDomainEventHandler(_fixture.DbContext);
        var domainEvent = new ClinicalNoteSignedDomainEvent(_noteId, _patientId, _encounterId, ClinicalNoteType.ProgressNote, DateTimeOffset.UtcNow);

        await handler.Handle(new DomainEventNotification<ClinicalNoteSignedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ClinicalNoteSigned);

        Assert.NotNull(timelineEvent);
        Assert.Equal(_encounterId, timelineEvent!.EncounterId);
        Assert.Contains("ProgressNote", timelineEvent.Summary);
    }

    [Fact]
    public async Task Amended_WithCorrection_CreatesTimelineEventSayingCorrected()
    {
        var handler = new ClinicalNoteAmendedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ClinicalNoteAmendedDomainEvent(_noteId, _patientId, _encounterId, ClinicalNoteAmendmentType.Correction);

        await handler.Handle(new DomainEventNotification<ClinicalNoteAmendedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ClinicalNoteAmended);

        Assert.NotNull(timelineEvent);
        Assert.Equal("Clinical note corrected", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
