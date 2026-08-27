using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.DeactivateWorkflowDefinition;

public sealed class DeactivateWorkflowDefinitionCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DeactivateWorkflowDefinitionCommand, Result>
{
    public async Task<Result> Handle(DeactivateWorkflowDefinitionCommand request, CancellationToken cancellationToken)
    {
        var definition = await dbContext.WorkflowDefinitions.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (definition is null)
            return Result.Failure(Error.NotFound("Workflow.DefinitionNotFound", $"Workflow definition '{request.Id}' was not found."));

        if (!definition.IsActive)
            return Result.Failure(Error.Conflict("Workflow.AlreadyInactive", "This workflow definition is already inactive."));

        definition.Deactivate();

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
