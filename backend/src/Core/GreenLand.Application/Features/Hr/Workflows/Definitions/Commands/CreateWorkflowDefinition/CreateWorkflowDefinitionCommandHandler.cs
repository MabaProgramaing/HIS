using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.CreateWorkflowDefinition;

public sealed class CreateWorkflowDefinitionCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CreateWorkflowDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkflowDefinitionCommand request, CancellationToken cancellationToken)
    {
        var definition = WorkflowDefinition.Create(request.Key, request.Name, request.Description, request.EntityType);

        dbContext.WorkflowDefinitions.Add(definition);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(definition.Id);
    }
}
