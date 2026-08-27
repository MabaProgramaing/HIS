using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Definitions.Commands.CreateWorkflowDefinition;

public sealed class CreateWorkflowDefinitionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext)
    : IRequestHandler<CreateWorkflowDefinitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkflowDefinitionCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToLowerInvariant();

        var codeTaken = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .AnyAsync(d => d.Code == code, cancellationToken);
        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict(
                "WorkflowDefinition.CodeTaken", $"A workflow definition with code '{code}' already exists."));

        var definition = WorkflowDefinition.Create(
            request.Code, request.Name, request.SourceModule, request.EntityType, request.Description);
        await unitOfWork.Repository<WorkflowDefinition>().AddAsync(definition, cancellationToken);

        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, request.StepsJson, "Initial draft.");
        await unitOfWork.Repository<WorkflowDefinitionVersion>().AddAsync(version, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(definition.Id);
    }
}
