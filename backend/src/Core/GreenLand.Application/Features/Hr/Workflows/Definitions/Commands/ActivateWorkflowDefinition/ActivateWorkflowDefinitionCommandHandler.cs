using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.ActivateWorkflowDefinition;

/// <summary>Enforces "only one active definition per Key" -- this needs a repository query, so it lives
/// here rather than on <c>WorkflowDefinition</c> itself (a partial unique DB index backs the same rule as
/// a last-resort constraint; this check exists to fail with a clean <c>Result</c> before that ever fires).</summary>
public sealed class ActivateWorkflowDefinitionCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ActivateWorkflowDefinitionCommand, Result>
{
    public async Task<Result> Handle(ActivateWorkflowDefinitionCommand request, CancellationToken cancellationToken)
    {
        var definition = await dbContext.WorkflowDefinitions.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (definition is null)
            return Result.Failure(Error.NotFound("Workflow.DefinitionNotFound", $"Workflow definition '{request.Id}' was not found."));

        if (definition.IsActive)
            return Result.Failure(Error.Conflict("Workflow.AlreadyActive", "This workflow definition is already active."));

        var stepCount = await dbContext.WorkflowStepDefinitions.CountAsync(s => s.WorkflowDefinitionId == definition.Id, cancellationToken);

        if (stepCount == 0)
            return Result.Failure(Error.Conflict("Workflow.NoSteps", "A workflow definition needs at least one step before it can be activated."));

        var anotherActiveExists = await dbContext.WorkflowDefinitions.AsNoTracking()
            .AnyAsync(d => d.Key == definition.Key && d.IsActive && d.Id != definition.Id, cancellationToken);

        if (anotherActiveExists)
            return Result.Failure(Error.Conflict("Workflow.AnotherActiveDefinitionExists", $"Another active workflow definition already exists for key '{definition.Key}'. Deactivate it first."));

        definition.Activate();

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
