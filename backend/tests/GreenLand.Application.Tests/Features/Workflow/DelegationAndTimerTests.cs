using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Instances.Commands.StartWorkflow;
using GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Workflow;

public class DelegationAndTimerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(DateTimeOffset.UtcNow);

    private readonly AppUser _initiator;
    private readonly AppUser _manager;
    private readonly AppUser _deputy;
    private readonly AppUser _director;

    public DelegationAndTimerTests()
    {
        _initiator = AppUser.Create("employee", "hash", PersonName.Create("Omar", "Zaid"), ContactInfo.Create("omar@example.com"));
        _manager = AppUser.Create("manager", "hash", PersonName.Create("Mona", "Said"), ContactInfo.Create("mona@example.com"));
        _deputy = AppUser.Create("deputy", "hash", PersonName.Create("Fadi", "Salem"), ContactInfo.Create("fadi@example.com"));
        _director = AppUser.Create("director", "hash", PersonName.Create("Nour", "Hamdan"), ContactInfo.Create("nour@example.com"));

        _fixture.DbContext.AppUsers.AddRange(_initiator, _manager, _deputy, _director);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void SeedPublishedDefinition(string code, string graph)
    {
        var definition = WorkflowDefinition.Create(code, "Test workflow", "hr", "Request", null);
        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, graph, null);
        version.Publish(_manager.Id, DateTimeOffset.UtcNow);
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

    private WorkflowTimerProcessor Processor() =>
        new(_fixture.DbContext, _clock, new WorkflowEngine(_fixture.DbContext, _clock),
            NullLogger<WorkflowTimerProcessor>.Instance);

    private string ManagerApprovalGraph(string extraStepFields = "") => $$$"""
        {
          "start": "managerApproval",
          "steps": [
            {
              "key": "managerApproval", "type": "Approval",
              "taskTitle": "Manager approval",
              "assignee": { "resolver": "SpecificUser", "userId": "{{{_manager.Id}}}" },
              {{{extraStepFields}}}
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    [Fact]
    public async Task ActiveDelegation_RedirectsTaskAndRecordsDelegatedAuthority()
    {
        _fixture.DbContext.PlatformWorkflowDelegations.Add(WorkflowDelegation.Create(
            _manager.Id, _deputy.Id, _clock.UtcNow.AddHours(-1), _clock.UtcNow.AddDays(7), null, "Vacation."));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        SeedPublishedDefinition("delegated-approval", ManagerApprovalGraph());
        var instanceId = await Start("delegated-approval");

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instanceId);
        Assert.Equal(_deputy.Id, task.AssigneeId);
        Assert.Equal(_manager.Id, task.OnBehalfOfId);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _deputy.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        var result = await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, WorkflowDecision.Approved, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        var decision = _fixture.DbContext.WorkflowApprovalDecisions.Single(d => d.WorkflowTaskId == task.Id);
        Assert.Equal(_deputy.Id, decision.ActorId);
        Assert.Equal(_manager.Id, decision.EffectivePrincipalId);
    }

    [Fact]
    public async Task RevokedDelegation_DoesNotRedirect()
    {
        var delegation = WorkflowDelegation.Create(
            _manager.Id, _deputy.Id, _clock.UtcNow.AddHours(-1), _clock.UtcNow.AddDays(7), null, null);
        delegation.Revoke(_clock.UtcNow);
        _fixture.DbContext.PlatformWorkflowDelegations.Add(delegation);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        SeedPublishedDefinition("revoked-delegation", ManagerApprovalGraph());
        var instanceId = await Start("revoked-delegation");

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instanceId);
        Assert.Equal(_manager.Id, task.AssigneeId);
        Assert.Null(task.OnBehalfOfId);
    }

    [Fact]
    public async Task TimerStep_SuspendsThenResumesWhenDue()
    {
        var graph = """
            {
              "start": "coolingOff",
              "steps": [
                { "key": "coolingOff", "type": "Timer", "delayMinutes": 60, "next": "done" },
                { "key": "done", "type": "Terminal", "outcome": "Completed" }
              ]
            }
            """;
        SeedPublishedDefinition("timer-flow", graph);
        var instanceId = await Start("timer-flow");

        Assert.Equal(WorkflowInstanceStatus.Waiting,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);
        Assert.Single(_fixture.DbContext.WorkflowTimers
            .Where(t => t.WorkflowInstanceId == instanceId && t.Status == WorkflowTimerStatus.Scheduled));

        // Not yet due: nothing fires.
        Assert.Equal(0, await Processor().ProcessDueTimersAsync(CancellationToken.None));

        _clock.UtcNow = _clock.UtcNow.AddMinutes(61);
        Assert.Equal(1, await Processor().ProcessDueTimersAsync(CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(WorkflowInstanceStatus.Completed,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instanceId).Status);
        Assert.Equal(WorkflowTimerStatus.Fired,
            _fixture.DbContext.WorkflowTimers.Single(t => t.WorkflowInstanceId == instanceId).Status);
    }

    [Fact]
    public async Task SlaReminderAndEscalation_NotifyWhenDue()
    {
        var extra = $"\"slaHours\": 10, \"reminderAtPercent\": 50, " +
                    $"\"escalateTo\": {{ \"resolver\": \"SpecificUser\", \"userId\": \"{_director.Id}\" }},";
        SeedPublishedDefinition("sla-flow", ManagerApprovalGraph(extra));
        var instanceId = await Start("sla-flow");

        Assert.Equal(2, _fixture.DbContext.WorkflowTimers.Count(t => t.WorkflowInstanceId == instanceId));

        // 50% of the 10-hour SLA: reminder fires, escalation does not.
        _clock.UtcNow = _clock.UtcNow.AddHours(5).AddMinutes(1);
        Assert.Equal(1, await Processor().ProcessDueTimersAsync(CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Single(_fixture.DbContext.WorkflowNotifications
            .Where(n => n.RecipientId == _manager.Id && n.Category == "sla-reminder"));

        // Past the due time: escalation notifies the director and the assignee.
        _clock.UtcNow = _clock.UtcNow.AddHours(5).AddMinutes(1);
        Assert.Equal(1, await Processor().ProcessDueTimersAsync(CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Single(_fixture.DbContext.WorkflowNotifications
            .Where(n => n.RecipientId == _director.Id && n.Category == "escalation"));
    }

    [Fact]
    public async Task DecidedTask_CancelsItsPendingTimers()
    {
        var extra = "\"slaHours\": 10,";
        SeedPublishedDefinition("sla-cancel", ManagerApprovalGraph(extra));
        var instanceId = await Start("sla-cancel");

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instanceId);
        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _manager.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, WorkflowDecision.Approved, null), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.All(
            _fixture.DbContext.WorkflowTimers.Where(t => t.WorkflowInstanceId == instanceId).ToList(),
            timer => Assert.Equal(WorkflowTimerStatus.Cancelled, timer.Status));
    }

    public void Dispose() => _fixture.Dispose();
}
