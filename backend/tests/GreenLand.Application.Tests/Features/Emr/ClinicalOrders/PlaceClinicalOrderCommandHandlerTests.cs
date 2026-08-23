using GreenLand.Application.Features.Emr.ClinicalOrders.Commands.PlaceClinicalOrder;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalOrders;

public class PlaceClinicalOrderCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _providerId;

    public PlaceClinicalOrderCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);
        _providerId = provider.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_PlacesOrder()
    {
        var currentUser = new FakeCurrentUserService { UserId = _providerId };
        var handler = new PlaceClinicalOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new PlaceClinicalOrderCommand(_patientId, _encounterId, OrderType.Laboratory, OrderPriority.Routine, "Rule out infection", null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var order = await _fixture.DbContext.ClinicalOrders.FindAsync(result.Value);
        Assert.NotNull(order);
        Assert.Equal(OrderStatus.Placed, order!.Status);
        Assert.Equal(_providerId, order.OrderingProviderId);
    }

    [Fact]
    public async Task Handle_WithEncounterBelongingToDifferentPatient_FailsValidation()
    {
        var otherPatient = Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var currentUser = new FakeCurrentUserService { UserId = _providerId };
        var handler = new PlaceClinicalOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new PlaceClinicalOrderCommand(otherPatient.Id, _encounterId, OrderType.Laboratory, OrderPriority.Routine, "Rule out infection", null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalOrder.InvalidEncounter", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithoutAuthenticatedUser_FailsUnauthorized()
    {
        var currentUser = new FakeCurrentUserService { UserId = null };
        var handler = new PlaceClinicalOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new PlaceClinicalOrderCommand(_patientId, _encounterId, OrderType.Laboratory, OrderPriority.Routine, "Rule out infection", null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.Unauthenticated", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
