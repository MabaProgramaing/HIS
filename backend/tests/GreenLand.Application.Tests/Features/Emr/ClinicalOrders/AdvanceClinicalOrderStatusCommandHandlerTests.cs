using GreenLand.Application.Features.Emr.ClinicalOrders.Commands.AdvanceClinicalOrderStatus;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalOrders;

public class AdvanceClinicalOrderStatusCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _orderId;

    public AdvanceClinicalOrderStatusCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var order = ClinicalOrder.Create(patient.Id, encounter.Id, OrderType.Laboratory, OrderPriority.Routine, provider.Id, "Rule out infection", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);
        _orderId = order.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ToAccepted_Succeeds()
    {
        var handler = new AdvanceClinicalOrderStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new AdvanceClinicalOrderStatusCommand(_orderId, OrderStatus.Accepted), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var order = await _fixture.DbContext.ClinicalOrders.FindAsync(_orderId);
        Assert.Equal(OrderStatus.Accepted, order!.Status);
    }

    [Fact]
    public async Task Handle_ToCompletedFromPlaced_FailsConflict()
    {
        var handler = new AdvanceClinicalOrderStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new AdvanceClinicalOrderStatusCommand(_orderId, OrderStatus.Completed), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalOrder.InvalidStatus", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownOrder_FailsNotFound()
    {
        var handler = new AdvanceClinicalOrderStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new AdvanceClinicalOrderStatusCommand(Guid.NewGuid(), OrderStatus.Accepted), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalOrder.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
