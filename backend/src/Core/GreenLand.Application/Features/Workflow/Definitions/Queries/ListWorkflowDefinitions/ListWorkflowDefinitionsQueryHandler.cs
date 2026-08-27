using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Definitions.DTOs;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Definitions.Queries.ListWorkflowDefinitions;

public sealed class ListWorkflowDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkflowDefinitionsQuery, Result<IReadOnlyList<WorkflowDefinitionSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<WorkflowDefinitionSummaryDto>>> Handle(
        ListWorkflowDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var definitions = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .Where(d => request.IncludeArchived || !d.IsArchived)
            .OrderBy(d => d.Code)
            .ToListAsync(cancellationToken);

        var definitionIds = definitions.Select(d => d.Id).ToList();
        var versions = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .Where(v => definitionIds.Contains(v.WorkflowDefinitionId))
            .Select(v => new { v.WorkflowDefinitionId, v.VersionNumber, v.Status })
            .ToListAsync(cancellationToken);

        var dtos = definitions.Select(d =>
        {
            var own = versions.Where(v => v.WorkflowDefinitionId == d.Id).ToList();
            var latest = own.OrderByDescending(v => v.VersionNumber).First();
            var published = own.FirstOrDefault(v => v.Status == WorkflowDefinitionVersionStatus.Published);

            return new WorkflowDefinitionSummaryDto(
                d.Id, d.Code, d.Name, d.Description, d.SourceModule, d.EntityType, d.IsArchived,
                latest.VersionNumber, latest.Status.ToString(), published?.VersionNumber);
        }).ToList();

        return Result.Success<IReadOnlyList<WorkflowDefinitionSummaryDto>>(dtos);
    }
}
