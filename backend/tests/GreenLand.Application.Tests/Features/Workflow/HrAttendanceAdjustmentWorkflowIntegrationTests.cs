using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.ApproveAttendanceAdjustment;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.HrAttendanceAdjustment;
using GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Workflow;

/// <summary>
/// End-to-end coverage of the HR attendance-adjustment onboarding seams, mirroring
/// <see cref="HrExpenseClaimWorkflowIntegrationTests"/> for a genuine 2-stage sequential chain (the
/// requesting employee's own manager via <c>DirectManager</c>, then the HR Officer role -- the same role
/// Requisition's HR stage uses). Unlike the other three migrations, the request has no separate draft/submit
/// step: <see cref="AttendanceAdjustmentRequest.Create"/> itself raises the onboarding domain event.
/// </summary>
public sealed class HrAttendanceAdjustmentWorkflowIntegrationTests : IDisposable
{
    private const string HrOfficerRole = "HR Officer";

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _facilityId;
    private readonly Guid _orgUnitId;
    private readonly Guid _submitterUserId;

    public HrAttendanceAdjustmentWorkflowIntegrationTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.Organizations.Add(organization);
        _fixture.DbContext.Facilities.Add(facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;

        var orgUnit = OrgUnit.Create(_facilityId, "OU-MAIN", "Operations", OrgUnitType.Department);
        _fixture.DbContext.OrgUnits.Add(orgUnit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _orgUnitId = orgUnit.Id;

        // WorkflowDefinitionSeeder needs at least one AppUser to record as the seeded definition's
        // "publisher" -- without one it silently skips seeding any definitions at all. Also doubles as the
        // workflow instance's InitiatorId (a real foreign key to AppUsers) for every test that doesn't care
        // who submitted -- the maker/checker test uses the manager's own id instead.
        var bootstrapUser = AppUser.Create("bootstrap", "hash", PersonName.Create("Bootstrap", "User"), ContactInfo.Create("bootstrap@example.com"));
        _fixture.DbContext.AppUsers.Add(bootstrapUser);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _submitterUserId = bootstrapUser.Id;

        WorkflowDefinitionSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Creates a staff Employee+AppUser holding the given role -- for the HR Officer stage.</summary>
    private (AppUser User, Employee Employee) CreateStaff(string number, string first, string last, string role)
    {
        // IdentitySeeder (which seeds this role in the real app) needs IPasswordHasher/IConfiguration
        // dependencies this fixture doesn't wire up -- create-or-get the role directly instead, exactly as
        // an administrator assigning it through the real admin UI would find (or create) it.
        var roleEntity = _fixture.DbContext.Roles.SingleOrDefault(r => r.Name == role);
        if (roleEntity is null)
        {
            roleEntity = Role.Create(role, role);
            _fixture.DbContext.Roles.Add(roleEntity);
            _fixture.DbContext.SaveChanges();
        }

        var user = AppUser.Create(number.ToLowerInvariant(), "hash", PersonName.Create(first, last), ContactInfo.Create($"{number}@example.com"));
        user.AssignRole(roleEntity);
        _fixture.DbContext.AppUsers.Add(user);

        var jobFamily = JobFamily.Create($"JF-{number}", "HR");
        var job = Job.Create($"J-{number}", "HR Staff", jobFamily.Id);
        var position = Position.Create($"POS-{number}", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);

        var employee = Employee.Create(
            number, PersonName.Create(first, last), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1m);
        employee.LinkAppUser(user.Id);
        _fixture.DbContext.Employees.Add(employee);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (user, employee);
    }

    /// <summary>Creates a requesting employee (and, unless <paramref name="employeeHasNoManager"/>, that
    /// employee's own direct manager, linked to an AppUser -- the manager-review stage's
    /// <c>DirectManager</c>/"employeeId" resolver target).</summary>
    private (Employee Employee, AppUser? ManagerUser, Employee? ManagerEmployee) CreateRequestingEmployee(bool employeeHasNoManager = false)
    {
        Guid? managerId = null;
        AppUser? managerUser = null;
        Employee? managerEmployee = null;

        if (!employeeHasNoManager)
        {
            var mgrJobFamily = JobFamily.Create("JF-MGR1", "Operations");
            var mgrJob = Job.Create("J-MGR1", "Manager", mgrJobFamily.Id);
            var mgrPosition = Position.Create("POS-MGR1", mgrJob.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
            _fixture.DbContext.AddRange(mgrJobFamily, mgrJob, mgrPosition);

            managerUser = AppUser.Create("mgr1", "hash", PersonName.Create("Salim", "Odeh"), ContactInfo.Create("mgr1@example.com"));
            _fixture.DbContext.AppUsers.Add(managerUser);

            managerEmployee = Employee.Create(
                "MGR1", PersonName.Create("Salim", "Odeh"), Gender.Male, new DateOnly(1980, 1, 1),
                new DateOnly(2010, 1, 1), EmployeeType.FullTime, mgrPosition.Id, 1m);
            managerEmployee.LinkAppUser(managerUser.Id);
            _fixture.DbContext.Employees.Add(managerEmployee);

            _fixture.DbContext.SaveChanges();
            _fixture.DbContext.ChangeTracker.Clear();

            managerId = managerEmployee.Id;
        }

        var jobFamily = JobFamily.Create("JF-REQ1", "Operations");
        var job = Job.Create("J-REQ1", "Staff", jobFamily.Id);
        var position = Position.Create("POS-REQ1", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);

        var employeeUser = AppUser.Create("req1", "hash", PersonName.Create("Nadia", "Farah"), ContactInfo.Create("req1@example.com"));
        _fixture.DbContext.AppUsers.Add(employeeUser);

        var employee = Employee.Create(
            "REQ1", PersonName.Create("Nadia", "Farah"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2018, 1, 1), EmployeeType.FullTime, position.Id, 1m, currentManagerId: managerId);
        employee.LinkAppUser(employeeUser.Id);
        _fixture.DbContext.Employees.Add(employee);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (employee, managerUser, managerEmployee);
    }

    /// <summary>Creates the request; unlike the other three migrations, creation itself lands the request
    /// Pending and raises the onboarding domain event -- there is no separate submit step to call.</summary>
    private AttendanceAdjustmentRequest CreateRequestPendingApproval(Guid employeeId, DateOnly date)
    {
        var request = AttendanceAdjustmentRequest.Create(
            employeeId, date, AttendanceAdjustmentType.MissingPunchCorrection,
            date.ToDateTime(new TimeOnly(9, 0)).ToUniversalTime(), null, "Forgot to badge in.");
        _fixture.DbContext.AttendanceAdjustmentRequests.Add(request);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return request;
    }

    private StartAttendanceAdjustmentApprovalWorkflowHandler StartHandler(Guid actorId) =>
        new(_fixture.DbContext, new FakeCurrentUserService { UserId = actorId }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock),
            NullLogger<StartAttendanceAdjustmentApprovalWorkflowHandler>.Instance);

    private ApplyAttendanceAdjustmentWorkflowOutcomeHandler OutcomeHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, NullLogger<ApplyAttendanceAdjustmentWorkflowOutcomeHandler>.Instance);

    [Fact]
    public async Task Creation_StartsManagerReviewStageFirst()
    {
        var (employee, managerUser, _) = CreateRequestingEmployee();
        CreateStaff("EMP1", "Huda", "Rashid", HrOfficerRole);

        var request = CreateRequestPendingApproval(employee.Id, new DateOnly(2026, 10, 5));
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<AttendanceAdjustmentRequestSubmittedDomainEvent>(
                new AttendanceAdjustmentRequestSubmittedDomainEvent(request.Id, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == request.Id.ToString());
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting, instance.Status);

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);
        Assert.Equal(managerUser!.Id, task.AssigneeId);
        Assert.Contains("Approve attendance correction", task.Title);
    }

    [Fact]
    public async Task Creation_WithEmployeeHavingNoManager_SkipsQuietly()
    {
        var (employee, _, _) = CreateRequestingEmployee(employeeHasNoManager: true);
        var request = CreateRequestPendingApproval(employee.Id, new DateOnly(2026, 10, 5));

        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<AttendanceAdjustmentRequestSubmittedDomainEvent>(
                new AttendanceAdjustmentRequestSubmittedDomainEvent(request.Id, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
        Assert.Equal(AttendanceAdjustmentStatus.Pending, _fixture.DbContext.AttendanceAdjustmentRequests.Single(r => r.Id == request.Id).Status);
    }

    [Fact]
    public async Task SoleManager_WhoIsAlsoTheInitiator_CannotBeAssignedTheirTeamMembersRequest()
    {
        var (employee, managerUser, _) = CreateRequestingEmployee();
        var request = CreateRequestPendingApproval(employee.Id, new DateOnly(2026, 10, 5));

        await StartHandler(managerUser!.Id).Handle(
            new DomainEventNotification<AttendanceAdjustmentRequestSubmittedDomainEvent>(
                new AttendanceAdjustmentRequestSubmittedDomainEvent(request.Id, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
    }

    [Fact]
    public async Task BothStagesApprove_OutcomeAppliesTheRequestWithTwoAuditedApprovalsAndUpdatesAttendance()
    {
        var (employee, managerUser, managerEmployee) = CreateRequestingEmployee();
        var (hrUser, hrEmployee) = CreateStaff("EMP1", "Huda", "Rashid", HrOfficerRole);

        var date = new DateOnly(2026, 10, 5);
        var request = CreateRequestPendingApproval(employee.Id, date);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<AttendanceAdjustmentRequestSubmittedDomainEvent>(
                new AttendanceAdjustmentRequestSubmittedDomainEvent(request.Id, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == request.Id.ToString());
        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = managerUser!.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));

        var managerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == managerUser.Id);
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(managerTask.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Approved, "Looks correct."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Manager approval alone must not apply the request -- HR still owns the second stage.
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        var hrDecide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = hrUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        var hrTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == hrUser.Id);
        Assert.True((await hrDecide.Handle(
            new DecideWorkflowTaskCommand(hrTask.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Approved, "Applied."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Completed,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(
                    instance.Id, HrAttendanceAdjustmentWorkflowCodes.DefinitionCode, "hr", "AttendanceAdjustmentRequest", request.Id.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var applied = _fixture.DbContext.AttendanceAdjustmentRequests.Single(r => r.Id == request.Id);
        Assert.Equal(AttendanceAdjustmentStatus.Applied, applied.Status);
        Assert.Null(applied.CurrentStage);

        var record = _fixture.DbContext.AttendanceRecords.Single(r => r.EmployeeId == employee.Id && r.AttendanceDate == date);
        Assert.Equal(request.RequestedCheckInAt, record.AdjustedCheckInAt);

        // Id (time-ordered Guid v7), not DecidedAt -- SQLite, used by this fixture, cannot ORDER BY a
        // DateTimeOffset column.
        var approvals = _fixture.DbContext.AttendanceAdjustmentApprovals.Where(a => a.AttendanceAdjustmentRequestId == request.Id).OrderBy(a => a.Id).ToList();
        Assert.Equal(2, approvals.Count);
        Assert.Equal(managerEmployee!.Id, approvals[0].ApproverId);
        Assert.Equal(AttendanceAdjustmentStage.ManagerReview, approvals[0].Stage);
        Assert.Equal(hrEmployee.Id, approvals[1].ApproverId);
        Assert.Equal(AttendanceAdjustmentStage.HrReview, approvals[1].Stage);
    }

    [Fact]
    public async Task ManagerRejects_OutcomeRejectsTheRequestWithoutInvolvingHr()
    {
        var (employee, managerUser, managerEmployee) = CreateRequestingEmployee();
        CreateStaff("EMP1", "Huda", "Rashid", HrOfficerRole);

        var request = CreateRequestPendingApproval(employee.Id, new DateOnly(2026, 10, 5));
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<AttendanceAdjustmentRequestSubmittedDomainEvent>(
                new AttendanceAdjustmentRequestSubmittedDomainEvent(request.Id, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == request.Id.ToString());
        var managerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == managerUser!.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = managerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(managerTask.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Rejected, "No corroborating evidence."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Rejected,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceRejectedDomainEvent>(
                new WorkflowInstanceRejectedDomainEvent(
                    instance.Id, HrAttendanceAdjustmentWorkflowCodes.DefinitionCode, "hr", "AttendanceAdjustmentRequest", request.Id.ToString(), "No corroborating evidence.")),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var rejected = _fixture.DbContext.AttendanceAdjustmentRequests.Single(r => r.Id == request.Id);
        Assert.Equal(AttendanceAdjustmentStatus.Rejected, rejected.Status);

        var approvals = _fixture.DbContext.AttendanceAdjustmentApprovals.Where(a => a.AttendanceAdjustmentRequestId == request.Id).ToList();
        Assert.Single(approvals);
        Assert.Equal(managerEmployee!.Id, approvals[0].ApproverId);
    }

    [Fact]
    public async Task DirectApproval_WhileWorkflowInstanceActive_IsRejected()
    {
        var (employee, _, _) = CreateRequestingEmployee();
        var request = CreateRequestPendingApproval(employee.Id, new DateOnly(2026, 10, 5));
        CreateStaff("EMP1", "Huda", "Rashid", HrOfficerRole);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<AttendanceAdjustmentRequestSubmittedDomainEvent>(
                new AttendanceAdjustmentRequestSubmittedDomainEvent(request.Id, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var randomApprover = Employee.Create(
            "EMPX", PersonName.Create("Random", "Person"), Gender.Male, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime,
            _fixture.DbContext.Positions.First().Id, 1m);
        _fixture.DbContext.Employees.Add(randomApprover);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var approveHandler = new ApproveAttendanceAdjustmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await approveHandler.Handle(
            new ApproveAttendanceAdjustmentCommand(request.Id, randomApprover.Id, "Approved directly, bypassing the platform."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AttendanceAdjustmentRequest.RoutedThroughWorkflowPlatform", result.FirstError.Code);
        Assert.Equal(AttendanceAdjustmentStatus.Pending, _fixture.DbContext.AttendanceAdjustmentRequests.Single(r => r.Id == request.Id).Status);
    }

    [Fact]
    public async Task DirectApproval_WithoutAnyWorkflowInstance_StillWorks()
    {
        var (employee, _, _) = CreateRequestingEmployee(employeeHasNoManager: true);
        var request = CreateRequestPendingApproval(employee.Id, new DateOnly(2026, 10, 5));

        // No HR Officer seeded/assigned in this test either, so no instance is ever started -- HR's own
        // screens must remain fully usable end to end (both stages, driven manually).
        var jobFamily = JobFamily.Create("JF-X", "HR");
        var job = Job.Create("J-X", "HR Staff", jobFamily.Id);
        var position = Position.Create("POS-X", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);
        var approver = Employee.Create(
            "EMPX", PersonName.Create("Direct", "Approver"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1m);
        _fixture.DbContext.Employees.Add(approver);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var first = await new ApproveAttendanceAdjustmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new ApproveAttendanceAdjustmentCommand(request.Id, approver.Id, "Manager approved."), CancellationToken.None);
        Assert.True(first.IsSuccess, first.IsFailure ? $"{first.FirstError.Code}: {first.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(AttendanceAdjustmentStatus.Pending, _fixture.DbContext.AttendanceAdjustmentRequests.AsNoTracking().Single(r => r.Id == request.Id).Status);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await new ApproveAttendanceAdjustmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new ApproveAttendanceAdjustmentCommand(request.Id, approver.Id, "HR applied."), CancellationToken.None);
        Assert.True(second.IsSuccess, second.IsFailure ? $"{second.FirstError.Code}: {second.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(AttendanceAdjustmentStatus.Applied, _fixture.DbContext.AttendanceAdjustmentRequests.AsNoTracking().Single(r => r.Id == request.Id).Status);
    }

    public void Dispose() => _fixture.Dispose();
}
