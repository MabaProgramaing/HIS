using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.MedicalHistory.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.MedicalHistory;

public class MedicalHistoryDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public MedicalHistoryDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task PastMedicalHistoryEntryAdded_CreatesTimelineEventWithConditionInSummary()
    {
        var handler = new PastMedicalHistoryEntryAddedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new PastMedicalHistoryEntryAddedDomainEvent(Guid.NewGuid(), _patientId, "Appendectomy");

        await handler.Handle(new DomainEventNotification<PastMedicalHistoryEntryAddedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.PastMedicalHistoryAdded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Appendectomy", timelineEvent!.Summary);
    }

    [Fact]
    public async Task FamilyHistoryEntryAdded_CreatesTimelineEventWithConditionInSummary()
    {
        var handler = new FamilyHistoryEntryAddedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new FamilyHistoryEntryAddedDomainEvent(Guid.NewGuid(), _patientId, "Diabetes");

        await handler.Handle(new DomainEventNotification<FamilyHistoryEntryAddedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.FamilyHistoryAdded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Diabetes", timelineEvent!.Summary);
    }

    [Fact]
    public async Task SocialHistoryEntryAdded_CreatesTimelineEventWithCategoryInSummary()
    {
        var handler = new SocialHistoryEntryAddedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new SocialHistoryEntryAddedDomainEvent(Guid.NewGuid(), _patientId, SocialHistoryCategory.Smoking);

        await handler.Handle(new DomainEventNotification<SocialHistoryEntryAddedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.SocialHistoryAdded);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Smoking", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
