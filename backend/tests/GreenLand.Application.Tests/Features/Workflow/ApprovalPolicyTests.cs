using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Instances.Commands.StartWorkflow;
using GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;
using GreenLand.Application.Features.Workflow.Tasks.Commands.ReassignWorkflowTask;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Workflow;

public class ApprovalPolicyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly AppUser _initiator;
    private readonly AppUser _memberOne;
    private readonly AppUser _memberTwo;
    private readonly AppUser _memberThree;

    public ApprovalPolicyTests()
    {
        _initiator = AppUser.Create("employee", "hash", PersonName.Create("Omar", "Zaid"), ContactInfo.Create("omar@example.com"));
        _memberOne = AppUser.Create("member.one", "hash", PersonName.Create("Lina", "Awad"), ContactInfo.Create("lina@example.com"));
        _memberTwo = AppUser.Create("member.two", "hash", PersonName.Create("Sami", "Odeh"), ContactInfo.Create("sami@example.com"));
        _memberThree = AppUser.Create("member.three", "hash", PersonName.Create("Rula", "Khalil"), ContactInfo.Create("rula@example.com"));

        var committee = Role.Create("Committee", "Approval committee members.");
        _memberOne.AssignRole(committee);
        _memberTwo.AssignRole(committee);
        _memberThree.AssignRole(committee);

        _fixture.DbContext.Roles.Add(committee);
        _fixture.DbContext.AppUsers.AddRange(_initiator, _memberOne, _memberTwo, _memberThree);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void SeedPublishedDefinition(string code, string policyFragment)
    {
        var graph = $$"""
            {
              "start": "committeeApproval",
              "steps": [
                {
                  "key": "committeeApproval", "type": "Approval",
                  "taskTitle": "Committee review",
                  "assignee": { "resolver": "Role", "roleName": "Committee" },
                  {{policyFragment}}
                  "next": "done"
                },
                { "key": "done", "type": "Terminal", "outcome": "Completed" }
              ]
            }
            """;

        var definition = WorkflowDefinition.Create(code, "Committee workflow", "hr", "Request", null);
        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, graph, null);
        version.Publish(_memberOne.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.PlatformWorkflowDefinitions.Add(definition);
        _fixture.DbContext.WorkflowDefinitionVersions.Add(version);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> Start(string code)
    {
        var handler = new StartWorkflowCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _initiator.Id }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock));
        var result = await handler.Handle(new StartWorkflowCommand(code, "req-1", "req-1", null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private async Task<GreenLand.Application.Common.Models.Result> Decide(Guid taskId, Guid actorId, WorkflowDecision decision, string? comment = null)
    {
        var handler = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = actorId },
            new WorkflowEngine(_fixture.DbContext, _clock));
        var result = await handler.Handle(new DecideWorkflowTaskCommand(taskId, decision, comment), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    private Guid TaskOf(Guid instanceId, Guid assigneeId) =>
        _fixture.DbContext.WorkflowTasks
            .Single(t => t.WorkflowInstanceId == instanceId && t.AssigneeId == assigneeId).Id;

    [Fact]
    public async Task AllPolicy_RequiresEveryApproverAndOneRejectionRejects()
    {
        SeedPublishedDefinition("all-approval", "\"policy\": \"All\",");
        var instanceId = await Start("all-approval");

        Assert.Equal(3, _fixture.DbContext.WorkflowTasks.Count(t => t.WorkflowInstanceId == instanceId));

        Assert.True((await Decide(TaskOf(instanceId, _memberOne.Id), _memberOne.Id, WorkflowDecision.Approved)).IsSuccess);
        Assert.Equal(WorkflowInstanceStatus.Waiting,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);

        Assert.True((await Decide(TaskOf(instanceId, _memberTwo.Id), _memberTwo.Id, WorkflowDecision.Approved)).IsSuccess);
        Assert.Equal(WorkflowInstanceStatus.Waiting,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);

        Assert.True((await Decide(TaskOf(instanceId, _memberThree.Id), _memberThree.Id, WorkflowDecision.Approved)).IsSuccess);
        Assert.Equal(WorkflowInstanceStatus.Completed,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);
    }

    [Fact]
    public async Task AllPolicy_SingleRejection_RejectsTheStep()
    {
        SeedPublishedDefinition("all-reject", "\"policy\": \"All\",");
        var instanceId = await Start("all-reject");

        Assert.True((await Decide(TaskOf(instanceId, _memberOne.Id), _memberOne.Id, WorkflowDecision.Approved)).IsSuccess);
        Assert.True((await Decide(TaskOf(instanceId, _memberTwo.Id), _memberTwo.Id, WorkflowDecision.Rejected, "Not compliant.")).IsSuccess);

        Assert.Equal(WorkflowInstanceStatus.Rejected,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);
        Assert.Equal(WorkflowTaskStatus.Cancelled,
            _fixture.DbContext.WorkflowTasks
                .Single(t => t.WorkflowInstanceId == instanceId && t.AssigneeId == _memberThree.Id).Status);
    }

    [Fact]
    public async Task QuorumPolicy_CompletesAtQuorumAndCancelsRemainder()
    {
        SeedPublishedDefinition("quorum-approval", "\"policy\": \"Quorum\", \"quorumCount\": 2,");
        var instanceId = await Start("quorum-approval");

        Assert.True((await Decide(TaskOf(instanceId, _memberOne.Id), _memberOne.Id, WorkflowDecision.Approved)).IsSuccess);
        Assert.Equal(WorkflowInstanceStatus.Waiting,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);

        Assert.True((await Decide(TaskOf(instanceId, _memberTwo.Id), _memberTwo.Id, WorkflowDecision.Approved)).IsSuccess);

        Assert.Equal(WorkflowInstanceStatus.Completed,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);
        Assert.Equal(WorkflowTaskStatus.Cancelled,
            _fixture.DbContext.WorkflowTasks
                .Single(t => t.WorkflowInstanceId == instanceId && t.AssigneeId == _memberThree.Id).Status);
    }

    [Fact]
    public async Task QuorumPolicy_RejectsWhenQuorumBecomesUnreachable()
    {
        SeedPublishedDefinition("quorum-reject", "\"policy\": \"Quorum\", \"quorumCount\": 2,");
        var instanceId = await Start("quorum-reject");

        Assert.True((await Decide(TaskOf(instanceId, _memberOne.Id), _memberOne.Id, WorkflowDecision.Rejected, "No.")).IsSuccess);
        Assert.Equal(WorkflowInstanceStatus.Waiting,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);

        Assert.True((await Decide(TaskOf(instanceId, _memberTwo.Id), _memberTwo.Id, WorkflowDecision.Rejected, "Also no.")).IsSuccess);

        Assert.Equal(WorkflowInstanceStatus.Rejected,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);
    }

    [Fact]
    public async Task ContextUserResolver_AssignsTheSuppliedUser()
    {
        var graph = """
            {
              "start": "managerApproval",
              "steps": [
                {
                  "key": "managerApproval", "type": "Approval",
                  "taskTitle": "Manager approval",
                  "assignee": { "resolver": "ContextUser", "contextKey": "managerUserId" },
                  "next": "done"
                },
                { "key": "done", "type": "Terminal", "outcome": "Completed" }
              ]
            }
            """;
        var definition = WorkflowDefinition.Create("context-approval", "Context workflow", "hr", "Request", null);
        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, graph, null);
        version.Publish(_memberOne.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.PlatformWorkflowDefinitions.Add(definition);
        _fixture.DbContext.WorkflowDefinitionVersions.Add(version);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new StartWorkflowCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _initiator.Id }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock));
        var result = await handler.Handle(
            new StartWorkflowCommand("context-approval", "req-1", "req-1",
                new Dictionary<string, string> { ["managerUserId"] = _memberTwo.Id.ToString() }),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == result.Value);
        Assert.Equal(_memberTwo.Id, task.AssigneeId);
    }

    [Fact]
    public async Task DisallowSelfApproval_ExcludesTheRequesterFromResolution()
    {
        _fixture.DbContext.ChangeTracker.Clear();
        var initiatorInCommittee = _fixture.DbContext.AppUsers.Single(u => u.Id == _memberOne.Id);

        SeedPublishedDefinition("sod-approval", "\"policy\": \"All\", \"disallowSelfApproval\": true,");

        // member one starts the workflow, so despite holding the Committee role they get no task.
        var handler = new StartWorkflowCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = initiatorInCommittee.Id }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock));
        var result = await handler.Handle(
            new StartWorkflowCommand("sod-approval", "req-1", "req-1", null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        var assignees = _fixture.DbContext.WorkflowTasks
            .Where(t => t.WorkflowInstanceId == result.Value)
            .Select(t => t.AssigneeId)
            .ToList();
        Assert.Equal(2, assignees.Count);
        Assert.DoesNotContain(initiatorInCommittee.Id, assignees);
    }

    [Fact]
    public async Task Reassign_ToRequester_IsBlockedBySod()
    {
        SeedPublishedDefinition("reassign-sod", "\"policy\": \"Any\",");
        var instanceId = await Start("reassign-sod");
        var taskId = TaskOf(instanceId, _memberOne.Id);

        var handler = new ReassignWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext,
            new FakeCurrentUserService { UserId = _memberTwo.Id }, _clock);
        var result = await handler.Handle(
            new ReassignWorkflowTaskCommand(taskId, _initiator.Id, "Cover absence."), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Workflow.SodViolation", result.FirstError.Code);
    }

    [Fact]
    public async Task Reassign_ToAnotherUser_ReassignsAndNotifies()
    {
        SeedPublishedDefinition("reassign-ok", "\"policy\": \"Any\",");
        var instanceId = await Start("reassign-ok");
        var taskId = TaskOf(instanceId, _memberOne.Id);

        var handler = new ReassignWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext,
            new FakeCurrentUserService { UserId = _memberTwo.Id }, _clock);
        var result = await handler.Handle(
            new ReassignWorkflowTaskCommand(taskId, _memberThree.Id, "Cover absence."), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.Id == taskId);
        Assert.Equal(_memberThree.Id, task.AssigneeId);
        Assert.Equal(WorkflowTaskStatus.Assigned, task.Status);
        Assert.Contains(_fixture.DbContext.WorkflowNotifications,
            n => n.RecipientId == _memberThree.Id && n.TaskId == taskId);
    }

    public void Dispose() => _fixture.Dispose();
}
