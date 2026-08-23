using GreenLand.Application.Features.Emr.MedicationOrders.Commands.AdvanceMedicationOrderStatus;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.MedicationOrders;

public class AdvanceMedicationOrderStatusCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _orderId;

    public AdvanceMedicationOrderStatusCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var prescriber = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(prescriber);

        var order = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500mg", MedicationRoute.Oral, "Three times daily",
            new DateOnly(2026, 1, 1), prescriber.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(order);
        _orderId = order.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ToOnHold_Succeeds()
    {
        var handler = new AdvanceMedicationOrderStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new AdvanceMedicationOrderStatusCommand(_orderId, MedicationOrderStatus.OnHold), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var order = await _fixture.DbContext.MedicationOrders.FindAsync(_orderId);
        Assert.Equal(MedicationOrderStatus.OnHold, order!.Status);
    }

    [Fact]
    public async Task Handle_ToOnHoldTwice_FailsConflict()
    {
        var handler = new AdvanceMedicationOrderStatusCommandHandler(_fixture.UnitOfWork);

        await handler.Handle(new AdvanceMedicationOrderStatusCommand(_orderId, MedicationOrderStatus.OnHold), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new AdvanceMedicationOrderStatusCommand(_orderId, MedicationOrderStatus.OnHold), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationOrder.InvalidStatus", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownOrder_FailsNotFound()
    {
        var handler = new AdvanceMedicationOrderStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new AdvanceMedicationOrderStatusCommand(Guid.NewGuid(), MedicationOrderStatus.OnHold), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationOrder.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
