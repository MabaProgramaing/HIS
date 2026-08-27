using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Definitions.Commands.UpdateWorkflowDefinitionDraft;

public sealed class UpdateWorkflowDefinitionDraftCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext)
    : IRequestHandler<UpdateWorkflowDefinitionDraftCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(UpdateWorkflowDefinitionDraftCommand request, CancellationToken cancellationToken)
    {
        var definitionExists = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .AnyAsync(d => d.Id == request.DefinitionId, cancellationToken);
        if (!definitionExists)
            return Result.Failure<Guid>(Error.NotFound(
                "WorkflowDefinition.NotFound", $"Workflow definition '{request.DefinitionId}' was not found."));

        var versions = await dbContext.WorkflowDefinitionVersions
            .Where(v => v.WorkflowDefinitionId == request.DefinitionId)
            .ToListAsync(cancellationToken);
        var latest = versions.OrderByDescending(v => v.VersionNumber).First();

        if (latest.Status is WorkflowDefinitionVersionStatus.Draft or WorkflowDefinitionVersionStatus.Invalid)
        {
            latest.UpdateSteps(request.StepsJson, request.ChangeReason);
            unitOfWork.Repository<WorkflowDefinitionVersion>().Update(latest);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(latest.Id);
        }

        var draft = WorkflowDefinitionVersion.Create(
            request.DefinitionId, latest.VersionNumber + 1, request.StepsJson, request.ChangeReason);
        await unitOfWork.Repository<WorkflowDefinitionVersion>().AddAsync(draft, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(draft.Id);
    }
}
