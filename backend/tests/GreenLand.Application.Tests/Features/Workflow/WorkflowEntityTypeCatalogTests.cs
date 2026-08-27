using GreenLand.Application.Features.Workflow.Definitions.Commands.CreateWorkflowDefinition;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Tests.Features.Workflow;

public class WorkflowEntityTypeCatalogTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private const string MinimalSteps = """
        {
          "start": "done",
          "steps": [ { "key": "done", "type": "Terminal", "outcome": "Completed" } ]
        }
        """;

    private CreateWorkflowDefinitionCommandHandler Handler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Create_WithUnknownEntityType_FailsValidation()
    {
        var result = await Handler().Handle(
            new CreateWorkflowDefinitionCommand("test-flow", "Test", "hr", "NotInCatalog", null, MinimalSteps),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WorkflowDefinition.UnknownEntityType", result.FirstError.Code);
    }

    [Fact]
    public async Task Create_WithCataloguedEntityType_Succeeds()
    {
        _fixture.DbContext.WorkflowEntityTypes.Add(
            WorkflowEntityType.Create("hr", "ExpenseClaim", "Expense Claim"));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(
            new CreateWorkflowDefinitionCommand("expense-approval", "Expense Approval", "HR", "ExpenseClaim", null, MinimalSteps),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    public void Dispose() => _fixture.Dispose();
}
