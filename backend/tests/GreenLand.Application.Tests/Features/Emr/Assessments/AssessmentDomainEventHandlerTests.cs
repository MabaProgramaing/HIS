using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Assessments.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Assessments;

public class AssessmentDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _assessmentId;

    public AssessmentDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var assessor = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(assessor);

        var assessment = Assessment.Create(_patientId, "Fall Risk", "Unsteady gait", assessor.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.Assessments.Add(assessment);
        _assessmentId = assessment.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Recorded_CreatesTimelineEvent()
    {
        var handler = new AssessmentRecordedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new AssessmentRecordedDomainEvent(_assessmentId, _patientId, "Fall Risk");

        await handler.Handle(new DomainEventNotification<AssessmentRecordedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.AssessmentRecorded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Fall Risk", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
