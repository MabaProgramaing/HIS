using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Patients.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class PatientDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public PatientDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task PatientCreated_CreatesTimelineEventWithNameInSummary()
    {
        var handler = new PatientCreatedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new PatientCreatedDomainEvent(_patientId);

        await handler.Handle(new DomainEventNotification<PatientCreatedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.PatientRegistered);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Amina", timelineEvent!.Summary);
        Assert.Contains("Haddad", timelineEvent.Summary);
    }

    [Fact]
    public async Task PatientDemographicsUpdated_CreatesTimelineEvent()
    {
        var handler = new PatientDemographicsUpdatedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new PatientDemographicsUpdatedDomainEvent(_patientId);

        await handler.Handle(new DomainEventNotification<PatientDemographicsUpdatedDomainEvent>(domainEvent), CancellationToken.None);

        var exists = await _fixture.DbContext.ClinicalTimelineEvents
            .AnyAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.PatientDemographicsUpdated);

        Assert.True(exists);
    }

    public void Dispose() => _fixture.Dispose();
}
