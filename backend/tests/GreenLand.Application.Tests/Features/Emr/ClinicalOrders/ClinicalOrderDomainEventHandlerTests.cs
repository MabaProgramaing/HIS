using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.ClinicalOrders.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalOrders;

public class ClinicalOrderDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _orderId;

    public ClinicalOrderDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var order = ClinicalOrder.Create(_patientId, _encounterId, OrderType.Laboratory, OrderPriority.Routine, provider.Id, "Rule out infection", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);
        _orderId = order.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Placed_CreatesTimelineEvent()
    {
        var handler = new ClinicalOrderPlacedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ClinicalOrderPlacedDomainEvent(_orderId, _patientId, _encounterId, OrderType.Laboratory);

        await handler.Handle(new DomainEventNotification<ClinicalOrderPlacedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.OrderPlaced);

        Assert.NotNull(timelineEvent);
        Assert.Equal(_encounterId, timelineEvent!.EncounterId);
    }

    [Fact]
    public async Task StatusChanged_CreatesTimelineEvent()
    {
        var handler = new ClinicalOrderStatusChangedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new ClinicalOrderStatusChangedDomainEvent(_orderId, _patientId, OrderStatus.Placed, OrderStatus.Accepted);

        await handler.Handle(new DomainEventNotification<ClinicalOrderStatusChangedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.OrderStatusChanged);

        Assert.NotNull(timelineEvent);
    }

    public void Dispose() => _fixture.Dispose();
}
