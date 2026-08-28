using GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallAssignment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.OnCall;

/// <summary>
/// P2 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md,
/// spec §12.4): <see cref="OnCallAssignment"/> was missing Priority and a named backup employee, and
/// nothing prevented double-booking the same employee onto two overlapping on-call windows. Confirmed
/// via grep to have had zero test coverage for this handler before this file.
/// </summary>
public sealed class CreateOnCallAssignmentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _orgUnitId;
    private readonly Guid _employeeId;
    private readonly Guid _backupEmployeeId;

    public CreateOnCallAssignmentCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-OC1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var backupPosition = Position.Create("POS-OC2", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        backupPosition.MarkFilled();

        var employee = Employee.Create(
            "OC-EMP", PersonName.Create("Test", "OnCall"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);
        var backupEmployee = Employee.Create(
            "OC-BACKUP", PersonName.Create("Test", "Backup"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, backupPosition.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, backupPosition, employee, backupEmployee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _orgUnitId = orgUnit.Id;
        _employeeId = employee.Id;
        _backupEmployeeId = backupEmployee.Id;
    }

    private CreateOnCallAssignmentCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidRequestWithPriorityAndBackup_CreatesTheAssignment()
    {
        var command = new CreateOnCallAssignmentCommand(
            _employeeId, _orgUnitId, OnCallType.Primary, new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 2, 8, 0, 0, TimeSpan.Zero), Priority: 1, BackupEmployeeId: _backupEmployeeId);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var assignment = _fixture.DbContext.OnCallAssignments.Single(a => a.Id == result.Value);
        Assert.Equal(1, assignment.Priority);
        Assert.Equal(_backupEmployeeId, assignment.BackupEmployeeId);
    }

    [Fact]
    public async Task Handle_NonExistentBackupEmployee_Fails()
    {
        var command = new CreateOnCallAssignmentCommand(
            _employeeId, _orgUnitId, OnCallType.Primary, new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 2, 8, 0, 0, TimeSpan.Zero), BackupEmployeeId: Guid.NewGuid());

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("OnCallAssignment.InvalidBackupEmployee", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_OverlappingWindowForTheSameEmployee_Fails()
    {
        var first = new CreateOnCallAssignmentCommand(
            _employeeId, _orgUnitId, OnCallType.Primary, new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 2, 8, 0, 0, TimeSpan.Zero));
        Assert.True((await CreateHandler().Handle(first, CancellationToken.None)).IsSuccess);

        var overlapping = new CreateOnCallAssignmentCommand(
            _employeeId, _orgUnitId, OnCallType.Secondary, new DateTimeOffset(2026, 3, 1, 20, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 2, 20, 0, 0, TimeSpan.Zero));

        var result = await CreateHandler().Handle(overlapping, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("OnCallAssignment.OverlapsExistingAssignment", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_BackToBackNonOverlappingWindow_Succeeds()
    {
        var first = new CreateOnCallAssignmentCommand(
            _employeeId, _orgUnitId, OnCallType.Primary, new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 2, 8, 0, 0, TimeSpan.Zero));
        Assert.True((await CreateHandler().Handle(first, CancellationToken.None)).IsSuccess);

        var backToBack = new CreateOnCallAssignmentCommand(
            _employeeId, _orgUnitId, OnCallType.Primary, new DateTimeOffset(2026, 3, 2, 8, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 3, 8, 0, 0, TimeSpan.Zero));

        var result = await CreateHandler().Handle(backToBack, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    public void Dispose() => _fixture.Dispose();
}
