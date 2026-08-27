using GreenLand.Application.Features.Hr.LeaveRequests.Commands.ApproveLeaveRequest;
using GreenLand.Application.Features.Hr.Notifications;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.LeaveRequests;

/// <summary>
/// Spec §183 financial period locking, cross-module: a <see cref="LeaveRequest"/> whose dates fall inside a
/// <see cref="PayrollRun"/> already <see cref="PayrollRunStatus.Locked"/> for that request's facility can no
/// longer reach final approval -- payroll has already been paid out for that period.
/// </summary>
public sealed class ApproveLeaveRequestPayrollLockTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture;
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _employeeId;
    private readonly Guid _approverId;
    private readonly Guid _leaveTypeId;
    private readonly Guid _facilityId;

    public ApproveLeaveRequestPayrollLockTests()
    {
        _fixture = new SqliteInMemoryFixture();

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true);

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Sara", "Youssef"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var approver = Employee.Create(
            "EMP2", PersonName.Create("Huda", "Rashid"), Gender.Female, new DateOnly(1985, 1, 1),
            new DateOnly(2018, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, leaveType, employee, approver);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
        _approverId = approver.Id;
        _leaveTypeId = leaveType.Id;
        _facilityId = facility.Id;
    }

    private ApproveLeaveRequestCommandHandler CreateHandler() => new(
        _fixture.UnitOfWork, _fixture.DbContext, _clock,
        new NotificationService(_fixture.DbContext, new FakeEmailService(), _clock, NullLogger<NotificationService>.Instance));

    private Guid CreateSubmittedLeaveRequest(DateOnly startDate, DateOnly endDate)
    {
        var leaveRequest = LeaveRequest.Create(_employeeId, _leaveTypeId, startDate, endDate, isHalfDay: false, "Vacation", null);
        leaveRequest.SubmitForApproval(totalDays: (endDate.DayNumber - startDate.DayNumber + 1), requiresHrApproval: false);

        _fixture.DbContext.LeaveRequests.Add(leaveRequest);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return leaveRequest.Id;
    }

    private void CreateLockedPayrollRun(DateOnly payPeriodStart, DateOnly payPeriodEnd)
    {
        var run = PayrollRun.Create($"PR-{Guid.NewGuid():N}", _facilityId, PayrollRunType.Regular, payPeriodStart, payPeriodEnd, null);
        run.StartDataCollection();
        run.Calculate(hasExceptions: false, exceptionSummary: null);
        run.Validate();
        run.CompleteExceptionReview();
        run.SubmitForApproval();
        run.AdvanceApproval(_clock.UtcNow);
        run.AdvanceApproval(_clock.UtcNow);
        run.Lock(_clock.UtcNow);

        _fixture.DbContext.PayrollRuns.Add(run);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task LeaveRequest_WithinLockedPayrollPeriod_IsRejected()
    {
        var start = new DateOnly(2026, 3, 10);
        var end = new DateOnly(2026, 3, 12);
        var leaveRequestId = CreateSubmittedLeaveRequest(start, end);

        CreateLockedPayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        var result = await CreateHandler().Handle(new ApproveLeaveRequestCommand(leaveRequestId, _approverId, "Approved"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LeaveRequest.PayrollPeriodLocked", result.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var stillPending = await _fixture.UnitOfWork.Repository<LeaveRequest>().GetByIdAsync(leaveRequestId, CancellationToken.None);
        Assert.Equal(LeaveRequestStatus.Pending, stillPending!.Status);
    }

    [Fact]
    public async Task LeaveRequest_OutsideAnyLockedPayrollPeriod_ApprovesNormally()
    {
        var start = new DateOnly(2026, 4, 10);
        var end = new DateOnly(2026, 4, 12);
        var leaveRequestId = CreateSubmittedLeaveRequest(start, end);

        // A locked run exists, but for an entirely different pay period -- must not block this request.
        CreateLockedPayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        var result = await CreateHandler().Handle(new ApproveLeaveRequestCommand(leaveRequestId, _approverId, "Approved"), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var approved = await _fixture.UnitOfWork.Repository<LeaveRequest>().GetByIdAsync(leaveRequestId, CancellationToken.None);
        Assert.Equal(LeaveRequestStatus.Approved, approved!.Status);
    }

    public void Dispose() => _fixture.Dispose();
}
