using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Referrals.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Referrals;

public class ReferralDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public ReferralDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task ReferralCreated_CreatesTimelineEventWithSpecialtyInSummary()
    {
        var handler = new ReferralCreatedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ReferralCreatedDomainEvent(Guid.NewGuid(), _patientId, "Cardiology", OrderPriority.Routine);

        await handler.Handle(new DomainEventNotification<ReferralCreatedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ReferralCreated);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Cardiology", timelineEvent!.Summary);
    }

    [Fact]
    public async Task ReferralStatusChanged_WithOutcome_IncludesOutcomeInSummary()
    {
        var handler = new ReferralStatusChangedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ReferralStatusChangedDomainEvent(
            Guid.NewGuid(), _patientId, ReferralStatus.Accepted, ReferralStatus.Completed, "Patient seen and treated");

        await handler.Handle(new DomainEventNotification<ReferralStatusChangedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.ReferralStatusChanged);

        Assert.NotNull(timelineEvent);
        Assert.Contains("Patient seen and treated", timelineEvent!.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
