using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.ClinicalDocuments.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalDocuments;

public class ClinicalDocumentDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public ClinicalDocumentDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task ClinicalDocumentUploaded_CreatesTimelineEventWithFileNameInSummary()
    {
        var handler = new ClinicalDocumentUploadedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ClinicalDocumentUploadedDomainEvent(Guid.NewGuid(), _patientId, ClinicalDocumentType.ScannedPaperRecord, "old-report.pdf");

        await handler.Handle(new DomainEventNotification<ClinicalDocumentUploadedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.DocumentUploaded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("old-report.pdf", timelineEvent!.Summary);
    }

    [Fact]
    public async Task ClinicalDocumentVerified_CreatesTimelineEvent()
    {
        var handler = new ClinicalDocumentVerifiedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ClinicalDocumentVerifiedDomainEvent(Guid.NewGuid(), _patientId);

        await handler.Handle(new DomainEventNotification<ClinicalDocumentVerifiedDomainEvent>(domainEvent), CancellationToken.None);

        var exists = await _fixture.DbContext.ClinicalTimelineEvents
            .AnyAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.DocumentVerified);

        Assert.True(exists);
    }

    public void Dispose() => _fixture.Dispose();
}
