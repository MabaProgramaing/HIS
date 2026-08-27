using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Hr.Notifications;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.HrLeave;
using GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Workflow;

/// <summary>
/// End-to-end coverage of the HR leave onboarding seams (spec J.1): submission starts a
/// direct-manager workflow, the manager's decision terminates it, and the outcome handler applies
/// HR's own final transition with revalidation.
/// </summary>
public class HrLeaveWorkflowIntegrationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly AppUser _employeeUser;
    private readonly AppUser _managerUser;
    private readonly Employee _employee;
    private readonly Employee _manager;
    private readonly LeaveType _leaveType;

    public HrLeaveWorkflowIntegrationTests()
    {
        _employeeUser = AppUser.Create("employee", "hash", PersonName.Create("Omar", "Zaid"), ContactInfo.Create("omar@example.com"));
        _managerUser = AppUser.Create("manager", "hash", PersonName.Create("Mona", "Said"), ContactInfo.Create("mona@example.com"));
        _fixture.DbContext.AppUsers.AddRange(_employeeUser, _managerUser);

        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        var orgUnit = OrgUnit.Create(facility.Id, "NURS", "Nursing", OrgUnitType.Department);
        var jobFamily = JobFamily.Create("CLIN", "Clinical");
        var job = Job.Create("NRS", "Nurse", jobFamily.Id);
        var position = Position.Create("NRS-1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        var managerPosition = Position.Create("NRS-MGR", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        _fixture.DbContext.Organizations.Add(organization);
        _fixture.DbContext.Facilities.Add(facility);
        _fixture.DbContext.OrgUnits.Add(orgUnit);
        _fixture.DbContext.JobFamilies.Add(jobFamily);
        _fixture.DbContext.Jobs.Add(job);
        _fixture.DbContext.Positions.AddRange(position, managerPosition);

        _manager = Employee.Create(
            "EMP-001", PersonName.Create("Mona", "Said"), Gender.Female,
            new DateOnly(1985, 5, 1), new DateOnly(2015, 1, 1), EmployeeType.FullTime, managerPosition.Id, 1m);
        _manager.LinkAppUser(_managerUser.Id);

        _employee = Employee.Create(
            "EMP-002", PersonName.Create("Omar", "Zaid"), Gender.Male,
            new DateOnly(1992, 3, 10), new DateOnly(2020, 6, 1), EmployeeType.FullTime, position.Id, 1m,
            currentManagerId: _manager.Id);
        _employee.LinkAppUser(_employeeUser.Id);

        _fixture.DbContext.Employees.AddRange(_manager, _employee);

        _leaveType = LeaveType.Create("UNPAID", "Unpaid Leave", isPaid: false);
        _fixture.DbContext.LeaveTypes.Add(_leaveType);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        WorkflowDefinitionSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private StartLeaveApprovalWorkflowHandler StartHandler(Guid actorId) =>
        new(_fixture.DbContext, new FakeCurrentUserService { UserId = actorId }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock),
            NullLogger<StartLeaveApprovalWorkflowHandler>.Instance);

    private ApplyLeaveWorkflowOutcomeHandler OutcomeHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock,
            new NotificationService(_fixture.DbContext, new FakeEmailService(), _clock, NullLogger<NotificationService>.Instance),
            NullLogger<ApplyLeaveWorkflowOutcomeHandler>.Instance);

    private LeaveRequest SeedPendingLeaveRequest()
    {
        var leaveRequest = LeaveRequest.Create(
            _employee.Id, _leaveType.Id,
            new DateOnly(2026, 9, 7), new DateOnly(2026, 9, 8), isHalfDay: false, "Family travel.", null);
        leaveRequest.SubmitForApproval(2m, requiresHrApproval: false);
        leaveRequest.ClearDomainEvents();
        _fixture.DbContext.LeaveRequests.Add(leaveRequest);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return leaveRequest;
    }

    [Fact]
    public async Task Submission_StartsDirectManagerWorkflowWithRenderedTitle()
    {
        var leaveRequest = SeedPendingLeaveRequest();

        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(leaveRequest.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances
            .Single(i => i.SourceEntityId == leaveRequest.Id.ToString());
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting, instance.Status);

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);
        Assert.Equal(_managerUser.Id, task.AssigneeId);
        Assert.Equal("Approve leave request for Omar Zaid", task.Title);
    }

    [Fact]
    public async Task Submission_WithoutManagerLink_SkipsQuietly()
    {
        _fixture.DbContext.ChangeTracker.Clear();
        var manager = _fixture.DbContext.Employees.Single(e => e.Id == _manager.Id);
        manager.LinkAppUser(null);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var leaveRequest = SeedPendingLeaveRequest();

        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(leaveRequest.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
    }

    [Fact]
    public async Task ManagerApproval_TerminatesWorkflowAndOutcomeApprovesTheLeave()
    {
        var leaveRequest = SeedPendingLeaveRequest();
        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(leaveRequest.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances
            .Single(i => i.SourceEntityId == leaveRequest.Id.ToString());
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _managerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, WorkflowDecision.Approved, "Enjoy."), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Completed,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        // The fixture's NoOpPublisher does not dispatch domain events, so apply the outcome
        // directly — production wiring publishes it through DispatchDomainEventsInterceptor.
        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(
                    instance.Id, HrLeaveWorkflowCodes.DefinitionCode, "hr", "LeaveRequest", leaveRequest.Id.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var updated = _fixture.DbContext.LeaveRequests.Single(l => l.Id == leaveRequest.Id);
        Assert.Equal(LeaveRequestStatus.Approved, updated.Status);

        var approval = _fixture.DbContext.LeaveRequestApprovals.Single(a => a.LeaveRequestId == leaveRequest.Id);
        Assert.Equal(_manager.Id, approval.ApproverId);
    }

    [Fact]
    public async Task ManagerRejection_OutcomeRejectsTheLeave()
    {
        var leaveRequest = SeedPendingLeaveRequest();
        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(leaveRequest.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances
            .Single(i => i.SourceEntityId == leaveRequest.Id.ToString());
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _managerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, WorkflowDecision.Rejected, "No coverage."), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceRejectedDomainEvent>(
                new WorkflowInstanceRejectedDomainEvent(
                    instance.Id, HrLeaveWorkflowCodes.DefinitionCode, "hr", "LeaveRequest",
                    leaveRequest.Id.ToString(), "No coverage.")),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var updated = _fixture.DbContext.LeaveRequests.Single(l => l.Id == leaveRequest.Id);
        Assert.Equal(LeaveRequestStatus.Rejected, updated.Status);
    }

    [Fact]
    public async Task Outcome_OnAlreadyDecidedRequest_IsNotApplied()
    {
        var leaveRequest = SeedPendingLeaveRequest();
        _fixture.DbContext.ChangeTracker.Clear();
        var tracked = _fixture.DbContext.LeaveRequests.Single(l => l.Id == leaveRequest.Id);
        tracked.Reject("Decided in HR first.");
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(
                    Guid.NewGuid(), HrLeaveWorkflowCodes.DefinitionCode, "hr", "LeaveRequest", leaveRequest.Id.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // Still Rejected — the stale workflow outcome must never force the domain state.
        Assert.Equal(LeaveRequestStatus.Rejected,
            _fixture.DbContext.LeaveRequests.Single(l => l.Id == leaveRequest.Id).Status);
    }

    public void Dispose() => _fixture.Dispose();
}
