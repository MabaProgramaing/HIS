using GreenLand.Application.Features.Emr.CarePlans.Commands.CreateCarePlan;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.CarePlans;

public class CreateCarePlanCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _nurseId;

    public CreateCarePlanCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var nurse = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(nurse);
        _nurseId = nurse.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_CreatesCarePlan()
    {
        var currentUser = new FakeCurrentUserService { UserId = _nurseId };
        var handler = new CreateCarePlanCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser);

        var command = new CreateCarePlanCommand(
            _patientId, "Impaired skin integrity", "Wound closure within 6 weeks", "Reposition every 2 hours", null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var carePlan = await _fixture.DbContext.CarePlans.FindAsync(result.Value);
        Assert.NotNull(carePlan);
        Assert.Equal(CarePlanStatus.Active, carePlan!.Status);
        Assert.Equal(_nurseId, carePlan.CreatedByUserId);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var currentUser = new FakeCurrentUserService { UserId = _nurseId };
        var handler = new CreateCarePlanCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser);

        var command = new CreateCarePlanCommand(
            Guid.NewGuid(), "Impaired skin integrity", "Wound closure", "Reposition every 2 hours", null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
