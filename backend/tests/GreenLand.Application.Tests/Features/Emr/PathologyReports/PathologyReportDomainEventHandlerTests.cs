using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.PathologyReports.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.PathologyReports;

public class PathologyReportDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _reportId;

    public PathologyReportDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var report = PathologyReport.Create(_patientId, "Skin biopsy, left forearm");
        _fixture.DbContext.PathologyReports.Add(report);
        _reportId = report.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Recorded_CreatesTimelineEvent()
    {
        var handler = new PathologyReportRecordedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new PathologyReportRecordedDomainEvent(_reportId, _patientId, "Skin biopsy, left forearm");

        await handler.Handle(new DomainEventNotification<PathologyReportRecordedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.PathologyReportRecorded);

        Assert.NotNull(timelineEvent);
    }

    [Fact]
    public async Task Amended_CreatesTimelineEvent()
    {
        var handler = new PathologyReportAmendedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new PathologyReportAmendedDomainEvent(_reportId, _patientId);

        await handler.Handle(new DomainEventNotification<PathologyReportAmendedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.PathologyReportAmended);

        Assert.NotNull(timelineEvent);
    }

    public void Dispose() => _fixture.Dispose();
}
