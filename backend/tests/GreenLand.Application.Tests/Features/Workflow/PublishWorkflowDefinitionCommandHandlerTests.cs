using GreenLand.Application.Features.Workflow.Definitions.Commands.PublishWorkflowDefinition;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Workflow;

public class PublishWorkflowDefinitionCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly AppUser _publisher;

    private const string ValidGraph = """
        {
          "start": "approval",
          "steps": [
            {
              "key": "approval", "type": "Approval", "taskTitle": "Approve",
              "assignee": { "resolver": "Initiator" }, "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    public PublishWorkflowDefinitionCommandHandlerTests()
    {
        _publisher = AppUser.Create("publisher", "hash", PersonName.Create("Adel", "Hasan"), ContactInfo.Create("adel@example.com"));
        _fixture.DbContext.AppUsers.Add(_publisher);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private PublishWorkflowDefinitionCommandHandler Handler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext,
            new FakeCurrentUserService { UserId = _publisher.Id }, new FakeDateTimeProvider());

    private WorkflowDefinition SeedDefinitionWithDraft(string stepsJson)
    {
        var definition = WorkflowDefinition.Create("test-flow", "Test flow", "hr", "LeaveRequest", null);
        _fixture.DbContext.PlatformWorkflowDefinitions.Add(definition);
        _fixture.DbContext.WorkflowDefinitionVersions.Add(
            WorkflowDefinitionVersion.Create(definition.Id, 1, stepsJson, null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return definition;
    }

    [Fact]
    public async Task Handle_ValidDraft_PublishesIt()
    {
        var definition = SeedDefinitionWithDraft(ValidGraph);

        var result = await Handler().Handle(new PublishWorkflowDefinitionCommand(definition.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        var version = _fixture.DbContext.WorkflowDefinitionVersions.Single(v => v.WorkflowDefinitionId == definition.Id);
        Assert.Equal(WorkflowDefinitionVersionStatus.Published, version.Status);
        Assert.Equal(_publisher.Id, version.PublishedBy);
    }

    [Fact]
    public async Task Handle_PublishingNewVersion_DeprecatesThePreviousOne()
    {
        var definition = SeedDefinitionWithDraft(ValidGraph);
        await Handler().Handle(new PublishWorkflowDefinitionCommand(definition.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        _fixture.DbContext.WorkflowDefinitionVersions.Add(
            WorkflowDefinitionVersion.Create(definition.Id, 2, ValidGraph, "Second revision."));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(new PublishWorkflowDefinitionCommand(definition.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value);
        var versions = _fixture.DbContext.WorkflowDefinitionVersions
            .Where(v => v.WorkflowDefinitionId == definition.Id)
            .ToDictionary(v => v.VersionNumber, v => v.Status);
        Assert.Equal(WorkflowDefinitionVersionStatus.Deprecated, versions[1]);
        Assert.Equal(WorkflowDefinitionVersionStatus.Published, versions[2]);
    }

    [Fact]
    public async Task Handle_GraphWithUnknownReference_FailsValidation()
    {
        var brokenGraph = """
            {
              "start": "approval",
              "steps": [
                {
                  "key": "approval", "type": "Approval", "taskTitle": "Approve",
                  "assignee": { "resolver": "Initiator" }, "next": "missingStep"
                }
              ]
            }
            """;
        var definition = SeedDefinitionWithDraft(brokenGraph);

        var result = await Handler().Handle(new PublishWorkflowDefinitionCommand(definition.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WorkflowDefinition.InvalidGraph", result.FirstError.Code);
        Assert.Contains("missingStep", result.FirstError.Message);
    }

    [Fact]
    public async Task Handle_GraphWithAutomaticCycle_FailsValidation()
    {
        var cyclicGraph = """
            {
              "start": "a",
              "steps": [
                {
                  "key": "a", "type": "Condition",
                  "condition": { "left": "x", "op": "Eq", "right": "1" },
                  "whenTrue": "b", "whenFalse": "done"
                },
                {
                  "key": "b", "type": "Condition",
                  "condition": { "left": "x", "op": "Eq", "right": "2" },
                  "whenTrue": "a", "whenFalse": "done"
                },
                { "key": "done", "type": "Terminal", "outcome": "Completed" }
              ]
            }
            """;
        var definition = SeedDefinitionWithDraft(cyclicGraph);

        var result = await Handler().Handle(new PublishWorkflowDefinitionCommand(definition.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Contains("cycle", result.FirstError.Message);
    }

    public void Dispose() => _fixture.Dispose();
}
