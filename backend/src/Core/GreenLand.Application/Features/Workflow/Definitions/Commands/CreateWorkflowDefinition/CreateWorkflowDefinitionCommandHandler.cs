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

        // Module/entity come from the curated catalog, never free text (spec §9).
        var sourceModule = request.SourceModule.Trim().ToLowerInvariant();
        var entityType = request.EntityType.Trim();
        var entityTypeKnown = await dbContext.WorkflowEntityTypes.AsNoTracking()
            .AnyAsync(t => t.IsActive && t.SourceModule == sourceModule && t.Code == entityType, cancellationToken);
        if (!entityTypeKnown)
            return Result.Failure<Guid>(Error.Validation(
                "WorkflowDefinition.UnknownEntityType",
                $"'{sourceModule}/{entityType}' is not a registered workflow entity type."));

        var definition = WorkflowDefinition.Create(
            request.Code, request.Name, request.SourceModule, request.EntityType, request.Description);
        await unitOfWork.Repository<WorkflowDefinition>().AddAsync(definition, cancellationToken);

        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, request.StepsJson, "Initial draft.");
        await unitOfWork.Repository<WorkflowDefinitionVersion>().AddAsync(version, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(definition.Id);
    }
}
