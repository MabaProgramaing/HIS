using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.CarePlans.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.CarePlans;

public class CarePlanDomainEventHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _carePlanId;

    public CarePlanDomainEventHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var nurse = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(nurse);

        var carePlan = CarePlan.Create(_patientId, "Impaired skin integrity", "Wound closure", "Reposition every 2 hours", nurse.Id);
        _fixture.DbContext.CarePlans.Add(carePlan);
        _carePlanId = carePlan.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Created_CreatesTimelineEvent()
    {
        var handler = new CarePlanCreatedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new CarePlanCreatedDomainEvent(_carePlanId, _patientId, "Impaired skin integrity");

        await handler.Handle(new DomainEventNotification<CarePlanCreatedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.CarePlanCreated);

        Assert.NotNull(timelineEvent);
    }

    [Fact]
    public async Task Closed_CreatesTimelineEvent()
    {
        var handler = new CarePlanClosedDomainEventHandler(_fixture.DbContext, new FakeDateTimeProvider());
        var domainEvent = new CarePlanClosedDomainEvent(_carePlanId, _patientId, CarePlanStatus.Achieved);

        await handler.Handle(new DomainEventNotification<CarePlanClosedDomainEvent>(domainEvent), CancellationToken.None);

        var timelineEvent = await _fixture.DbContext.ClinicalTimelineEvents
            .FirstOrDefaultAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.CarePlanClosed);

        Assert.NotNull(timelineEvent);
    }

    public void Dispose() => _fixture.Dispose();
}
