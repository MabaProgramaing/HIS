using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Allergies.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Allergies;

public class AllergyDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _allergyId;

    public AllergyDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var recorder = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(recorder);

        var allergy = Allergy.Create(
            _patientId, AllergyCategory.Medication, "Penicillin", "Hives", AllergySeverity.Severe, AllergyCriticality.High,
            AllergyVerificationStatus.Confirmed, recorder.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.Allergies.Add(allergy);
        _allergyId = allergy.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Recorded_CreatesTimelineEvent()
    {
        var handler = new AllergyRecordedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new AllergyRecordedDomainEvent(_allergyId, _patientId, "Penicillin", AllergyCriticality.High);

        await handler.Handle(new DomainEventNotification<AllergyRecordedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.AllergyRecorded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Penicillin", timelineEvent!.Summary);
    }

    [Fact]
    public async Task StatusChanged_CreatesTimelineEvent()
    {
        var handler = new AllergyStatusChangedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new AllergyStatusChangedDomainEvent(_allergyId, _patientId, AllergyStatus.Active, AllergyStatus.Resolved);

        await handler.Handle(new DomainEventNotification<AllergyStatusChangedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.AllergyStatusChanged);

        Assert.NotNull(timelineEvent);
    }

    public void Dispose() => _fixture.Dispose();
}
