using GreenLand.Application.Features.Hr.LegalHolds.Commands.LiftLegalHold;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.LegalHolds;

public sealed class LiftLegalHoldCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly Guid _holdId;

    public LiftLegalHoldCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var hold = LegalHold.Create(employee.Id, "Reason", null, Guid.NewGuid(), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, hold);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _holdId = hold.Id;
    }

    private LiftLegalHoldCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _currentUser, new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task Handle_ActiveHold_LiftsItRecordingLiftingUser()
    {
        var result = await CreateHandler().Handle(new LiftLegalHoldCommand(_holdId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var hold = _fixture.DbContext.LegalHolds.Single(h => h.Id == _holdId);
        Assert.False(hold.IsActive);
        Assert.Equal(_currentUser.UserId, hold.LiftedByUserId);
        Assert.NotNull(hold.LiftedAt);
    }

    [Fact]
    public async Task Handle_AlreadyLiftedHold_Fails()
    {
        await CreateHandler().Handle(new LiftLegalHoldCommand(_holdId), CancellationToken.None);

        var result = await CreateHandler().Handle(new LiftLegalHoldCommand(_holdId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LegalHold.AlreadyLifted", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentHold_Fails()
    {
        var result = await CreateHandler().Handle(new LiftLegalHoldCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LegalHold.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
