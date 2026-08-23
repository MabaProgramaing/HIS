using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.WoundAssessments.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.WoundAssessments;

public class WoundAssessmentDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _assessmentId;

    public WoundAssessmentDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var nurse = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(nurse);

        var assessment = WoundAssessment.Create(_patientId, "Left heel, lateral aspect", "Pressure Injury", nurse.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.WoundAssessments.Add(assessment);
        _assessmentId = assessment.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Recorded_CreatesTimelineEvent()
    {
        var handler = new WoundAssessmentRecordedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new WoundAssessmentRecordedDomainEvent(_assessmentId, _patientId, "Left heel, lateral aspect");

        await handler.Handle(new DomainEventNotification<WoundAssessmentRecordedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.WoundAssessmentRecorded);

        Assert.NotNull(timelineEvent);
    }

    public void Dispose() => _fixture.Dispose();
}
