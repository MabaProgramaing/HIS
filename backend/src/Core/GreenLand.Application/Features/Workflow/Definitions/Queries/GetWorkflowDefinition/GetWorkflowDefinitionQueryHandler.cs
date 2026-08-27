using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Definitions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Definitions.Queries.GetWorkflowDefinition;

public sealed class GetWorkflowDefinitionQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWorkflowDefinitionQuery, Result<WorkflowDefinitionDetailDto>>
{
    public async Task<Result<WorkflowDefinitionDetailDto>> Handle(
        GetWorkflowDefinitionQuery request, CancellationToken cancellationToken)
    {
        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == request.DefinitionId, cancellationToken);

        if (definition is null)
            return Result.Failure<WorkflowDefinitionDetailDto>(Error.NotFound(
                "WorkflowDefinition.NotFound", $"Workflow definition '{request.DefinitionId}' was not found."));

        var versions = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .Where(v => v.WorkflowDefinitionId == definition.Id)
            .ToListAsync(cancellationToken);

        var versionDtos = versions
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new WorkflowDefinitionVersionDto(
                v.Id, v.VersionNumber, v.Status.ToString(), v.StepsJson, v.ChangeReason, v.PublishedAt, v.CreatedAt))
            .ToList();

        return Result.Success(new WorkflowDefinitionDetailDto(
            definition.Id, definition.Code, definition.Name, definition.Description,
            definition.SourceModule, definition.EntityType, definition.IsArchived, versionDtos));
    }
}
