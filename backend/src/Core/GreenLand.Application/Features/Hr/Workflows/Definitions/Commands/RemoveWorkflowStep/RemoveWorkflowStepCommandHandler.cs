using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.RemoveWorkflowStep;

public sealed class RemoveWorkflowStepCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<RemoveWorkflowStepCommand, Result>
{
    public async Task<Result> Handle(RemoveWorkflowStepCommand request, CancellationToken cancellationToken)
    {
        var definition = await dbContext.WorkflowDefinitions
            .Include("_steps")
            .FirstOrDefaultAsync(d => d.Id == request.WorkflowDefinitionId, cancellationToken);

        if (definition is null)
            return Result.Failure(Error.NotFound("Workflow.DefinitionNotFound", $"Workflow definition '{request.WorkflowDefinitionId}' was not found."));

        if (definition.IsActive)
            return Result.Failure(Error.Conflict("Workflow.DefinitionPublished", "Cannot remove a step from a published workflow definition. Deactivate it and create a new definition instead."));

        if (definition.Steps.All(s => s.Id != request.StepId))
            return Result.Failure(Error.NotFound("Workflow.StepNotFound", $"Step '{request.StepId}' does not belong to this workflow definition."));

        definition.RemoveStep(request.StepId);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
