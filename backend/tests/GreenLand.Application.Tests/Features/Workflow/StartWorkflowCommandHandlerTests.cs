using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Instances.Commands.StartWorkflow;
using GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Workflow;

public class StartWorkflowCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly AppUser _initiator;
    private readonly AppUser _manager;
    private readonly AppUser _hrOfficer;

    public StartWorkflowCommandHandlerTests()
    {
        _initiator = AppUser.Create("employee", "hash", PersonName.Create("Omar", "Zaid"), ContactInfo.Create("omar@example.com"));
        _manager = AppUser.Create("manager", "hash", PersonName.Create("Mona", "Said"), ContactInfo.Create("mona@example.com"));
        _hrOfficer = AppUser.Create("hr.officer", "hash", PersonName.Create("Huda", "Nimr"), ContactInfo.Create("huda@example.com"));

        var hrRole = Role.Create("HR", "Human resources staff.");
        _hrOfficer.AssignRole(hrRole);

        _fixture.DbContext.Roles.Add(hrRole);
        _fixture.DbContext.AppUsers.AddRange(_initiator, _manager, _hrOfficer);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void SeedPublishedDefinition(string code, string stepsJson)
    {
        var definition = WorkflowDefinition.Create(code, "Test workflow", "hr", "LeaveRequest", null);
        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, stepsJson, null);
        version.Publish(_manager.Id, DateTimeOffset.UtcNow);

        _fixture.DbContext.PlatformWorkflowDefinitions.Add(definition);
        _fixture.DbContext.WorkflowDefinitionVersions.Add(version);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private string SequentialApprovalGraph() => $$$"""
        {
          "start": "managerApproval",
          "steps": [
            {
              "key": "managerApproval", "type": "Approval",
              "taskTitle": "Approve leave for {{employeeName}}",
              "assignee": { "resolver": "SpecificUser", "userId": "{{{_manager.Id}}}" },
              "slaHours": 24, "next": "hrApproval"
            },
            {
              "key": "hrApproval", "type": "Approval",
              "taskTitle": "HR review",
              "assignee": { "resolver": "Role", "roleName": "HR" },
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    private StartWorkflowCommandHandler StartHandler(Guid actorId) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = actorId }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock));

    private DecideWorkflowTaskCommandHandler DecideHandler(Guid actorId) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = actorId },
            new WorkflowEngine(_fixture.DbContext, _clock));

    [Fact]
    public async Task Handle_SequentialApprovalChain_RunsStartToCompletion()
    {
        SeedPublishedDefinition("hr-leave-approval", SequentialApprovalGraph());

        var startResult = await StartHandler(_initiator.Id).Handle(
            new StartWorkflowCommand("hr-leave-approval", "leave-1", "leave-1",
                new Dictionary<string, string> { ["employeeName"] = "Omar Zaid" }),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(startResult.IsSuccess);
        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == startResult.Value);
        Assert.Equal(WorkflowInstanceStatus.Waiting, instance.Status);
        Assert.Equal("managerApproval", instance.CurrentStepKey);

        var managerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);
        Assert.Equal(_manager.Id, managerTask.AssigneeId);
        Assert.Equal("Approve leave for Omar Zaid", managerTask.Title);
        Assert.NotNull(managerTask.DueAt);
        Assert.Single(_fixture.DbContext.WorkflowNotifications.Where(n => n.RecipientId == _manager.Id));

        var managerDecision = await DecideHandler(_manager.Id).Handle(
            new DecideWorkflowTaskCommand(managerTask.Id, WorkflowDecision.Approved, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(managerDecision.IsSuccess);
        var hrTask = _fixture.DbContext.WorkflowTasks
            .Single(t => t.WorkflowInstanceId == instance.Id && t.StepKey == "hrApproval");
        Assert.Equal(_hrOfficer.Id, hrTask.AssigneeId);

        var hrDecision = await DecideHandler(_hrOfficer.Id).Handle(
            new DecideWorkflowTaskCommand(hrTask.Id, WorkflowDecision.Approved, "Balance verified."), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(hrDecision.IsSuccess);
        var finished = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id);
        Assert.Equal(WorkflowInstanceStatus.Completed, finished.Status);
        Assert.Null(finished.ActiveBusinessKey);
        Assert.Equal(2, _fixture.DbContext.WorkflowApprovalDecisions.Count(d => d.WorkflowInstanceId == instance.Id));
        Assert.Single(_fixture.DbContext.WorkflowNotifications
            .Where(n => n.RecipientId == _initiator.Id && n.Category == "workflow-outcome"));
    }

    [Fact]
    public async Task Handle_DuplicateBusinessKey_ReturnsExistingInstance()
    {
        SeedPublishedDefinition("hr-leave-approval", SequentialApprovalGraph());
        var command = new StartWorkflowCommand("hr-leave-approval", "leave-1", "leave-1", null);

        var first = await StartHandler(_initiator.Id).Handle(command, CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var second = await StartHandler(_initiator.Id).Handle(command, CancellationToken.None);

        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value, second.Value);
        Assert.Equal(1, _fixture.DbContext.PlatformWorkflowInstances.Count());
    }

    [Fact]
    public async Task Handle_Rejection_TerminatesWorkflowAndRecordsDecision()
    {
        SeedPublishedDefinition("hr-leave-approval", SequentialApprovalGraph());
        var startResult = await StartHandler(_initiator.Id).Handle(
            new StartWorkflowCommand("hr-leave-approval", "leave-2", "leave-2", null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var managerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == startResult.Value);
        var rejection = await DecideHandler(_manager.Id).Handle(
            new DecideWorkflowTaskCommand(managerTask.Id, WorkflowDecision.Rejected, "No coverage that week."),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(rejection.IsSuccess);
        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == startResult.Value);
        Assert.Equal(WorkflowInstanceStatus.Rejected, instance.Status);
        var decision = _fixture.DbContext.WorkflowApprovalDecisions.Single(d => d.WorkflowInstanceId == instance.Id);
        Assert.Equal(WorkflowDecision.Rejected, decision.Decision);
        Assert.Equal("No coverage that week.", decision.Comment);
    }

    [Fact]
    public async Task Handle_StaleSecondDecision_ReturnsConflict()
    {
        SeedPublishedDefinition("hr-leave-approval", SequentialApprovalGraph());
        var startResult = await StartHandler(_initiator.Id).Handle(
            new StartWorkflowCommand("hr-leave-approval", "leave-3", "leave-3", null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var managerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == startResult.Value);
        await DecideHandler(_manager.Id).Handle(
            new DecideWorkflowTaskCommand(managerTask.Id, WorkflowDecision.Approved, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var replay = await DecideHandler(_manager.Id).Handle(
            new DecideWorkflowTaskCommand(managerTask.Id, WorkflowDecision.Approved, null), CancellationToken.None);

        Assert.True(replay.IsFailure);
        Assert.Equal("WorkflowTask.AlreadyClosed", replay.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonAssigneeDecision_IsForbidden()
    {
        SeedPublishedDefinition("hr-leave-approval", SequentialApprovalGraph());
        var startResult = await StartHandler(_initiator.Id).Handle(
            new StartWorkflowCommand("hr-leave-approval", "leave-4", "leave-4", null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var managerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == startResult.Value);
        var result = await DecideHandler(_initiator.Id).Handle(
            new DecideWorkflowTaskCommand(managerTask.Id, WorkflowDecision.Approved, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WorkflowTask.NotAssignee", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ConditionStep_RoutesOnContextValue()
    {
        var graph = $$"""
            {
              "start": "amountCheck",
              "steps": [
                {
                  "key": "amountCheck", "type": "Condition",
                  "condition": { "left": "amount", "op": "Gt", "right": "1000" },
                  "whenTrue": "managerApproval", "whenFalse": "autoDone"
                },
                {
                  "key": "managerApproval", "type": "Approval",
                  "taskTitle": "Approve high-value request",
                  "assignee": { "resolver": "SpecificUser", "userId": "{{_manager.Id}}" },
                  "next": "autoDone"
                },
                { "key": "autoDone", "type": "Terminal", "outcome": "Completed" }
              ]
            }
            """;
        SeedPublishedDefinition("amount-approval", graph);

        var lowValue = await StartHandler(_initiator.Id).Handle(
            new StartWorkflowCommand("amount-approval", "req-low", "req-low",
                new Dictionary<string, string> { ["amount"] = "500" }),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(lowValue.IsSuccess);
        Assert.Equal(WorkflowInstanceStatus.Completed,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == lowValue.Value).Status);

        var highValue = await StartHandler(_initiator.Id).Handle(
            new StartWorkflowCommand("amount-approval", "req-high", "req-high",
                new Dictionary<string, string> { ["amount"] = "1500" }),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(highValue.IsSuccess);
        var highInstance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == highValue.Value);
        Assert.Equal(WorkflowInstanceStatus.Waiting, highInstance.Status);
        Assert.Equal("managerApproval", highInstance.CurrentStepKey);
    }

    [Fact]
    public async Task Handle_UnpublishedDefinition_Fails()
    {
        var definition = WorkflowDefinition.Create("draft-only", "Draft workflow", "hr", "LeaveRequest", null);
        _fixture.DbContext.PlatformWorkflowDefinitions.Add(definition);
        _fixture.DbContext.WorkflowDefinitionVersions.Add(
            WorkflowDefinitionVersion.Create(definition.Id, 1, SequentialApprovalGraph(), null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await StartHandler(_initiator.Id).Handle(
            new StartWorkflowCommand("draft-only", "x", "x", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WorkflowDefinition.NotPublished", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
