using GreenLand.Application.Features.Hr.AttendancePeriods.Commands.CloseAttendancePeriod;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.AttendancePeriods;

/// <summary>
/// P1 gap-analysis finding (spec §13.5): "Expose unresolved exceptions before payroll cutoff" -- closing
/// a period always succeeds (the spec says expose, not block), but must report how many missing-punch/
/// unexplained-absence records are still open. First test coverage this handler has ever had.
/// </summary>
public sealed class CloseAttendancePeriodCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CloseAttendancePeriodCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock);

    private (Guid FacilityId, Guid EmployeeId) SeedFacilityAndEmployee()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-AP1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "AP-EMP", PersonName.Create("Test", "Period"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (facility.Id, employee.Id);
    }

    [Fact]
    public async Task Handle_UnderReviewWithNoExceptions_ClosesWithZeroCount()
    {
        var (facilityId, _) = SeedFacilityAndEmployee();
        var period = AttendancePeriod.Create(facilityId, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        period.SubmitForReview(DateTimeOffset.UtcNow);
        _fixture.DbContext.AttendancePeriods.Add(period);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CloseAttendancePeriodCommand(period.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(0, result.Value.UnresolvedExceptionCount);

        var reloaded = _fixture.DbContext.AttendancePeriods.Single(p => p.Id == period.Id);
        Assert.Equal(AttendancePeriodStatus.Closed, reloaded.Status);
    }

    [Fact]
    public async Task Handle_UnderReviewWithUnresolvedMissingPunch_ClosesButReportsCount()
    {
        var (facilityId, employeeId) = SeedFacilityAndEmployee();

        var record = AttendanceRecord.Create(
            employeeId, new DateOnly(2026, 3, 10),
            new AttendanceCalculationResult(null, null, null, 0, 480, 0, 0, 0, 0, 0, 0, 0, true, false, false, false, false),
            DateTimeOffset.UtcNow);
        _fixture.DbContext.AttendanceRecords.Add(record);

        var period = AttendancePeriod.Create(facilityId, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        period.SubmitForReview(DateTimeOffset.UtcNow);
        _fixture.DbContext.AttendancePeriods.Add(period);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CloseAttendancePeriodCommand(period.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(1, result.Value.UnresolvedExceptionCount);
    }

    [Fact]
    public async Task Handle_StillOpen_Fails()
    {
        var (facilityId, _) = SeedFacilityAndEmployee();
        var period = AttendancePeriod.Create(facilityId, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        _fixture.DbContext.AttendancePeriods.Add(period);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CloseAttendancePeriodCommand(period.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AttendancePeriod.CannotClose", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
