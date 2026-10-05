using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.ApproveLeaveRequest;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.RejectLeaveRequest;
using GreenLand.Application.Features.Hr.LeaveRequests.Queries.GetLeaveRequestById;
using GreenLand.Application.Features.Hr.LeaveRequests.Queries.ListLeaveRequests;
using GreenLand.Application.Features.Hr.Mss.Approvals;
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
    public async Task Notifications_OpenTheTaskForTheApprover_AndTheLeaveRequestForTheInitiator()
    {
        // The shell's notification bell navigates only by deepLink; a null link is a notification that
        // cannot be opened.
        var leaveRequest = SeedPendingLeaveRequest();
        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(leaveRequest.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances
            .Single(i => i.SourceEntityId == leaveRequest.Id.ToString());
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);

        var assigned = _fixture.DbContext.WorkflowNotifications.Single(n => n.TaskId == task.Id);
        Assert.Equal(_managerUser.Id, assigned.RecipientId);
        Assert.Equal($"/workflow/tasks/{task.Id}", assigned.DeepLink);
        // A message key the reader's client renders in their language; the English stays as the fallback.
        Assert.Equal("approvalRequired", assigned.TitleKey);
        Assert.Equal("Approval required", assigned.Title);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _managerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, WorkflowDecision.Approved, null), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var outcome = _fixture.DbContext.WorkflowNotifications
            .Single(n => n.RecipientId == _employeeUser.Id && n.Category == WorkflowNotificationCategories.WorkflowOutcome);
        Assert.Equal($"/hr/leave-requests/{leaveRequest.Id}", outcome.DeepLink);
        Assert.Equal("workflowOutcomeTitle", outcome.TitleKey);
        Assert.Equal("workflowOutcomeBody", outcome.BodyKey);
        Assert.Contains("\"outcome\":\"completed\"", outcome.MessageParams);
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
    public async Task DirectApproval_WhileWorkflowInstanceActive_IsRejected()
    {
        var leaveRequest = SeedPendingLeaveRequest();
        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(leaveRequest.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // The platform now owns this decision (Submission_StartsDirectManagerWorkflowWithRenderedTitle
        // proves the instance actually started) -- HR's own direct approve must defer to it.
        var approveHandler = new ApproveLeaveRequestCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock,
            new NotificationService(_fixture.DbContext, new FakeEmailService(), _clock, NullLogger<NotificationService>.Instance));

        var result = await approveHandler.Handle(
            new ApproveLeaveRequestCommand(leaveRequest.Id, _manager.Id, "Approved directly, bypassing the platform."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LeaveRequest.RoutedThroughWorkflowPlatform", result.FirstError.Code);

        var stillPending = _fixture.DbContext.LeaveRequests.Single(l => l.Id == leaveRequest.Id);
        Assert.Equal(LeaveRequestStatus.Pending, stillPending.Status);

        // ...and the platform instance is untouched, still waiting on the manager's task -- not left
        // in a state where both a direct decision and a pending task disagree about the outcome.
        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == leaveRequest.Id.ToString());
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting, instance.Status);
    }

    [Fact]
    public async Task DirectRejection_WhileWorkflowInstanceActive_IsRejected()
    {
        var leaveRequest = SeedPendingLeaveRequest();
        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(leaveRequest.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var rejectHandler = new RejectLeaveRequestCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock,
            new NotificationService(_fixture.DbContext, new FakeEmailService(), _clock, NullLogger<NotificationService>.Instance));

        var result = await rejectHandler.Handle(
            new RejectLeaveRequestCommand(leaveRequest.Id, _manager.Id, "Rejected directly, bypassing the platform."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LeaveRequest.RoutedThroughWorkflowPlatform", result.FirstError.Code);

        var stillPending = _fixture.DbContext.LeaveRequests.Single(l => l.Id == leaveRequest.Id);
        Assert.Equal(LeaveRequestStatus.Pending, stillPending.Status);
    }

    [Fact]
    public async Task DirectApproval_WithoutAnyWorkflowInstance_StillWorks()
    {
        // No StartHandler call here -- e.g. the manager has no linked app user (see
        // Submission_WithoutManagerLink_SkipsQuietly). HR's own screens must remain fully usable.
        var leaveRequest = SeedPendingLeaveRequest();

        var approveHandler = new ApproveLeaveRequestCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock,
            new NotificationService(_fixture.DbContext, new FakeEmailService(), _clock, NullLogger<NotificationService>.Instance));

        var result = await approveHandler.Handle(
            new ApproveLeaveRequestCommand(leaveRequest.Id, _manager.Id, "Approved directly."), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(LeaveRequestStatus.Approved, _fixture.DbContext.LeaveRequests.Single(l => l.Id == leaveRequest.Id).Status);
    }

    [Fact]
    public async Task MssPendingApprovals_ExcludesRequestsOwnedByAnActivePlatformInstance()
    {
        var routed = SeedPendingLeaveRequest();
        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(routed.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // A second, unrelated request for the same employee that never got routed (e.g. seeded before
        // the definition existed) -- must still show up for MSS to decide directly.
        var unrouted = SeedPendingLeaveRequest();

        var resolver = new FixedManagerTeamResolver(_manager, [_employee.Id]);
        var handler = new MssListPendingLeaveApprovalsQueryHandler(resolver, _fixture.DbContext);

        var result = await handler.Handle(new MssListPendingLeaveApprovalsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var ids = result.Value.Select(r => r.Id).ToList();
        Assert.DoesNotContain(routed.Id, ids);
        Assert.Contains(unrouted.Id, ids);
    }

    private sealed class FixedManagerTeamResolver(Employee manager, IReadOnlyList<Guid> directReports) : ICurrentEmployeeResolver
    {
        public Task<Result<Employee>> ResolveCurrentEmployeeAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(manager));

        public Task<Result<ManagerTeamContext>> ResolveManagerTeamAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new ManagerTeamContext(manager, directReports)));
    }

    [Fact]
    public async Task GetById_FlagsWhetherAnActivePlatformInstanceOwnsTheRequest()
    {
        // Spec §14 follow-up: the HR-admin detail screen needs to know this so it can show "decide it
        // from your workflow tasks" instead of an Approve/Reject button LeaveWorkflowRoutingGuard would
        // just refuse -- the same reason MSS's pending-approvals list already excludes these requests.
        var routed = SeedPendingLeaveRequest();
        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(routed.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var unrouted = SeedPendingLeaveRequest();

        var handler = new GetLeaveRequestByIdQueryHandler(_fixture.DbContext);

        var routedResult = await handler.Handle(new GetLeaveRequestByIdQuery(routed.Id), CancellationToken.None);
        var unroutedResult = await handler.Handle(new GetLeaveRequestByIdQuery(unrouted.Id), CancellationToken.None);

        Assert.True(routedResult.IsSuccess);
        Assert.True(routedResult.Value.IsRoutedThroughWorkflowPlatform);
        Assert.True(unroutedResult.IsSuccess);
        Assert.False(unroutedResult.Value.IsRoutedThroughWorkflowPlatform);
    }

    [Fact]
    public async Task List_FlagsWhetherAnActivePlatformInstanceOwnsEachRequest()
    {
        var routed = SeedPendingLeaveRequest();
        await StartHandler(_employeeUser.Id).Handle(
            new DomainEventNotification<LeaveRequestSubmittedDomainEvent>(
                new LeaveRequestSubmittedDomainEvent(routed.Id, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var unrouted = SeedPendingLeaveRequest();

        var handler = new ListLeaveRequestsQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new ListLeaveRequestsQuery(null, null, 1, 50), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Items.Single(r => r.Id == routed.Id).IsRoutedThroughWorkflowPlatform);
        Assert.False(result.Value.Items.Single(r => r.Id == unrouted.Id).IsRoutedThroughWorkflowPlatform);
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
