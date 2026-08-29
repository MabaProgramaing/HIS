using GreenLand.Application.Features.Hr.LegalHolds.Commands.PlaceLegalHold;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.LegalHolds;

/// <summary>First test coverage for placing a legal hold (spec §52) -- the real, enforceable block on an
/// employee's records, as opposed to the merely-informational retention-policy registry.</summary>
public sealed class PlaceLegalHoldCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly Guid _employeeId;

    public PlaceLegalHoldCommandHandlerTests()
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

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
    }

    private PlaceLegalHoldCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task Handle_ValidRequest_CreatesActiveHoldRecordingPlacingUser()
    {
        var result = await CreateHandler().Handle(new PlaceLegalHoldCommand(_employeeId, "Pending wrongful-termination litigation", "CASE-2026-001"), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var hold = _fixture.DbContext.LegalHolds.Single(h => h.Id == result.Value);
        Assert.Equal(_employeeId, hold.EmployeeId);
        Assert.Equal("Pending wrongful-termination litigation", hold.Reason);
        Assert.Equal("CASE-2026-001", hold.CaseReference);
        Assert.Equal(_currentUser.UserId, hold.PlacedByUserId);
        Assert.True(hold.IsActive);
    }

    [Fact]
    public async Task Handle_NonExistentEmployee_Fails()
    {
        var result = await CreateHandler().Handle(new PlaceLegalHoldCommand(Guid.NewGuid(), "Reason", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LegalHold.EmployeeNotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_EmployeeAlreadyOnHold_Fails()
    {
        await CreateHandler().Handle(new PlaceLegalHoldCommand(_employeeId, "First hold", null), CancellationToken.None);

        var result = await CreateHandler().Handle(new PlaceLegalHoldCommand(_employeeId, "Second hold", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LegalHold.AlreadyActive", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
