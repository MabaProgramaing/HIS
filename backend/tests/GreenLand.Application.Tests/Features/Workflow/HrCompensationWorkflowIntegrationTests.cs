using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.CancelCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.RejectCompensationChangeRequest;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.HrCompensation;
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
/// End-to-end coverage of the HR compensation onboarding seams, mirroring
/// <see cref="HrLeaveWorkflowIntegrationTests"/>: submission starts a direct-manager workflow, the manager's
/// decision terminates it, and the outcome handler applies HR's own final transition with revalidation --
/// including the compensation-specific "Returned" outcome, which the engine advances the same way as
/// "Approved" (see the class doc on <see cref="ApplyCompensationWorkflowOutcomeHandler"/>).
/// </summary>
public sealed class HrCompensationWorkflowIntegrationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly AppUser _managerUser;
    private readonly Employee _employee;
    private readonly Employee _manager;
    private readonly Guid _oldContractId;

    public HrCompensationWorkflowIntegrationTests()
    {
        var employeeUser = AppUser.Create("employee", "hash", PersonName.Create("Omar", "Zaid"), ContactInfo.Create("omar@example.com"));
        _managerUser = AppUser.Create("manager", "hash", PersonName.Create("Mona", "Said"), ContactInfo.Create("mona@example.com"));
        _fixture.DbContext.AppUsers.AddRange(employeeUser, _managerUser);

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
        _employee.LinkAppUser(employeeUser.Id);

        _fixture.DbContext.Employees.AddRange(_manager, _employee);
        _fixture.DbContext.SaveChanges();

        var contract = EmploymentContract.Create(
            "C-0001", _employee.Id, position.Id, ContractType.Permanent, new DateOnly(2020, 6, 1), null,
            probationMonths: 3, noticePeriodDays: 30, baseSalary: 4000m, allowancesTotal: null, workHoursPerWeek: 40, clauses: null);
        contract.Activate();
        _fixture.DbContext.EmploymentContracts.Add(contract);
        _oldContractId = contract.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        WorkflowDefinitionSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private StartCompensationApprovalWorkflowHandler StartHandler(Guid actorId) =>
        new(_fixture.DbContext, new FakeCurrentUserService { UserId = actorId }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock),
            NullLogger<StartCompensationApprovalWorkflowHandler>.Instance);

    private ApplyCompensationWorkflowOutcomeHandler OutcomeHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, NullLogger<ApplyCompensationWorkflowOutcomeHandler>.Instance);

    private CompensationChangeRequest SeedPendingRequest(decimal proposedSalary = 4500m)
    {
        var request = CompensationChangeRequest.Create(
            _employee.Id, CompensationChangeType.Merit, 4000m, proposedSalary,
            new DateOnly(2026, 10, 1), "Annual review", 90m, null);
        request.SubmitForApproval();
        request.ClearDomainEvents();
        _fixture.DbContext.CompensationChangeRequests.Add(request);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return request;
    }

    private async Task StartWorkflowAsync(Guid requestId)
    {
        await StartHandler(_employee.AppUserId!.Value).Handle(
            new DomainEventNotification<CompensationChangeRequestSubmittedDomainEvent>(
                new CompensationChangeRequestSubmittedDomainEvent(requestId, _employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Submission_StartsDirectManagerWorkflowWithRenderedTitle()
    {
        var request = SeedPendingRequest();
        await StartWorkflowAsync(request.Id);

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == request.Id.ToString());
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting, instance.Status);

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);
        Assert.Equal(_managerUser.Id, task.AssigneeId);
        Assert.Equal("Approve compensation change for Omar Zaid", task.Title);
    }

    [Fact]
    public async Task Submission_WithoutManagerLink_SkipsQuietly()
    {
        var manager = _fixture.DbContext.Employees.Single(e => e.Id == _manager.Id);
        manager.LinkAppUser(null);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var request = SeedPendingRequest();
        await StartWorkflowAsync(request.Id);

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
    }

    [Fact]
    public async Task ManagerApproval_TerminatesWorkflowAndOutcomeApprovesAndCreatesContract()
    {
        var request = SeedPendingRequest(4500m);
        await StartWorkflowAsync(request.Id);

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == request.Id.ToString());
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _managerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, WorkflowDecision.Approved, "Well deserved."), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Completed, _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        // The fixture's NoOpPublisher does not dispatch domain events, so apply the outcome directly --
        // production wiring publishes it through DispatchDomainEventsInterceptor.
        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(
                    instance.Id, HrCompensationWorkflowCodes.DefinitionCode, "hr", "CompensationChangeRequest", request.Id.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var updated = _fixture.DbContext.CompensationChangeRequests.Single(r => r.Id == request.Id);
        Assert.Equal(CompensationRequestStatus.Approved, updated.Status);
        Assert.NotNull(updated.ResultingContractId);

        var newContract = _fixture.DbContext.EmploymentContracts.Single(c => c.Id == updated.ResultingContractId!.Value);
        Assert.Equal(4500m, newContract.BaseSalary);
        Assert.Equal(ContractStatus.Active, newContract.Status);
        Assert.Equal(ContractStatus.Superseded, _fixture.DbContext.EmploymentContracts.Single(c => c.Id == _oldContractId).Status);
    }

    [Fact]
    public async Task ManagerRejection_OutcomeRejectsTheRequest()
    {
        var request = SeedPendingRequest();
        await StartWorkflowAsync(request.Id);

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == request.Id.ToString());
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _managerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, WorkflowDecision.Rejected, "Budget frozen this quarter."), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceRejectedDomainEvent>(
                new WorkflowInstanceRejectedDomainEvent(
                    instance.Id, HrCompensationWorkflowCodes.DefinitionCode, "hr", "CompensationChangeRequest",
                    request.Id.ToString(), "Budget frozen this quarter.")),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var updated = _fixture.DbContext.CompensationChangeRequests.Single(r => r.Id == request.Id);
        Assert.Equal(CompensationRequestStatus.Rejected, updated.Status);
    }

    [Fact]
    public async Task ManagerReturnsForModification_OutcomeReturnsRatherThanApproves()
    {
        // The engine advances a "Returned" decision the exact same way as "Approved" (see the class doc on
        // ApplyCompensationWorkflowOutcomeHandler) -- this is the test that actually proves the outcome
        // handler disambiguates from the real recorded decision instead of assuming Completed == Approved.
        var request = SeedPendingRequest();
        await StartWorkflowAsync(request.Id);

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == request.Id.ToString());
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _managerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, WorkflowDecision.Returned, "Please add a peer comparison first."), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Confirmed: the instance really did complete, not reject -- exactly the ambiguity being tested.
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Completed, _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(
                    instance.Id, HrCompensationWorkflowCodes.DefinitionCode, "hr", "CompensationChangeRequest", request.Id.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var updated = _fixture.DbContext.CompensationChangeRequests.Single(r => r.Id == request.Id);
        Assert.Equal(CompensationRequestStatus.ReturnedForModification, updated.Status);
        Assert.Null(updated.ResultingContractId);
    }

    [Fact]
    public async Task DirectApproval_WhileWorkflowInstanceActive_IsRejected()
    {
        var request = SeedPendingRequest();
        await StartWorkflowAsync(request.Id);

        var approveHandler = new ApproveCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await approveHandler.Handle(
            new ApproveCompensationChangeRequestCommand(request.Id, _manager.Id, "Approved directly, bypassing the platform."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompensationChangeRequest.RoutedThroughWorkflowPlatform", result.FirstError.Code);
        Assert.Equal(CompensationRequestStatus.Pending, _fixture.DbContext.CompensationChangeRequests.Single(r => r.Id == request.Id).Status);
    }

    [Fact]
    public async Task DirectRejection_WhileWorkflowInstanceActive_IsRejected()
    {
        var request = SeedPendingRequest();
        await StartWorkflowAsync(request.Id);

        var rejectHandler = new RejectCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await rejectHandler.Handle(
            new RejectCompensationChangeRequestCommand(request.Id, _manager.Id, "Rejected directly, bypassing the platform."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompensationChangeRequest.RoutedThroughWorkflowPlatform", result.FirstError.Code);
    }

    [Fact]
    public async Task DirectApproval_WithoutAnyWorkflowInstance_StillWorks()
    {
        // No StartWorkflowAsync call -- e.g. the manager has no linked app user. HR's own screens must
        // remain fully usable.
        var request = SeedPendingRequest(4500m);

        var approveHandler = new ApproveCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await approveHandler.Handle(
            new ApproveCompensationChangeRequestCommand(request.Id, _manager.Id, "Approved directly."), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(CompensationRequestStatus.Approved, _fixture.DbContext.CompensationChangeRequests.Single(r => r.Id == request.Id).Status);
    }

    [Fact]
    public async Task Outcome_OnAlreadyDecidedRequest_IsNotApplied()
    {
        var request = SeedPendingRequest();
        var tracked = _fixture.DbContext.CompensationChangeRequests.Single(r => r.Id == request.Id);
        tracked.MarkRejected("Decided in HR first.");
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(
                    Guid.NewGuid(), HrCompensationWorkflowCodes.DefinitionCode, "hr", "CompensationChangeRequest", request.Id.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // Still Rejected -- the stale workflow outcome must never force the domain state.
        Assert.Equal(CompensationRequestStatus.Rejected, _fixture.DbContext.CompensationChangeRequests.Single(r => r.Id == request.Id).Status);
    }

    [Fact]
    public async Task Cancel_WhileWorkflowInstanceActive_CancelsThePlatformInstanceToo()
    {
        var request = SeedPendingRequest();
        await StartWorkflowAsync(request.Id);

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == request.Id.ToString());

        var cancelHandler = new CancelCompensationChangeRequestCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _managerUser.Id }, _clock);
        var result = await cancelHandler.Handle(
            new CancelCompensationChangeRequestCommand(request.Id, "No longer needed."), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(CompensationRequestStatus.Cancelled, _fixture.DbContext.CompensationChangeRequests.Single(r => r.Id == request.Id).Status);
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Cancelled, _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);
    }

    public void Dispose() => _fixture.Dispose();
}
