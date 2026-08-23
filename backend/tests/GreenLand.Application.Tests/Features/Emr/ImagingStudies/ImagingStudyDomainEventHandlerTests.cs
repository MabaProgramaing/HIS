using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.ImagingStudies.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.ImagingStudies;

public class ImagingStudyDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _studyId;

    public ImagingStudyDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var study = ImagingStudy.Create(_patientId, ImagingModality.XRay, "Chest", Laterality.NotApplicable, provider.Id, "Cough");
        _fixture.DbContext.ImagingStudies.Add(study);
        _studyId = study.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Recorded_CreatesTimelineEvent()
    {
        var handler = new ImagingStudyRecordedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ImagingStudyRecordedDomainEvent(_studyId, _patientId, ImagingModality.XRay, "Chest");

        await handler.Handle(new DomainEventNotification<ImagingStudyRecordedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ImagingStudyRecorded);

        Assert.NotNull(timelineEvent);
    }

    [Fact]
    public async Task Reported_CreatesTimelineEvent()
    {
        var handler = new ImagingStudyReportedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ImagingStudyReportedDomainEvent(_studyId, _patientId, "Chest");

        await handler.Handle(new DomainEventNotification<ImagingStudyReportedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ImagingStudyReported);

        Assert.NotNull(timelineEvent);
    }

    public void Dispose() => _fixture.Dispose();
}
