using GreenLand.Application.Features.Emr.CarePlans.Commands.CloseCarePlan;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.CarePlans;

public class CloseCarePlanCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _carePlanId;

    public CloseCarePlanCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var nurse = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(nurse);

        var carePlan = CarePlan.Create(patient.Id, "Impaired skin integrity", "Wound closure", "Reposition every 2 hours", nurse.Id);
        _fixture.DbContext.CarePlans.Add(carePlan);
        _carePlanId = carePlan.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_ClosesCarePlan()
    {
        var handler = new CloseCarePlanCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new CloseCarePlanCommand(_carePlanId, CarePlanStatus.Achieved, "Wound healed"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var carePlan = await _fixture.DbContext.CarePlans.FindAsync(_carePlanId);
        Assert.Equal(CarePlanStatus.Achieved, carePlan!.Status);
    }

    [Fact]
    public async Task Handle_CalledTwice_SecondCallFailsConflict()
    {
        var handler = new CloseCarePlanCommandHandler(_fixture.UnitOfWork);

        await handler.Handle(new CloseCarePlanCommand(_carePlanId, CarePlanStatus.Achieved, "Wound healed"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new CloseCarePlanCommand(_carePlanId, CarePlanStatus.Discontinued, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CarePlan.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
