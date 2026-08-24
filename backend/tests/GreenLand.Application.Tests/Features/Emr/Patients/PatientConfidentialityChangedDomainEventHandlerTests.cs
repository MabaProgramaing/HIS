using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Patients.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class PatientConfidentialityChangedDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WritesTimelineEventWithNewLevel()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new PatientConfidentialityChangedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new PatientConfidentialityChangedDomainEvent(patient.Id, PatientConfidentialityLevel.Restricted);

        await handler.Handle(new DomainEventNotification<PatientConfidentialityChangedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == patient.Id && e.EventType == ClinicalTimelineEventTypes.PatientConfidentialityChanged);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Restricted", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
