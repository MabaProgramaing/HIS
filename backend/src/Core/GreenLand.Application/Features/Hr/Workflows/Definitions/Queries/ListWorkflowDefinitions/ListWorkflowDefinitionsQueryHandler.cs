using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Workflows.Definitions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Queries.ListWorkflowDefinitions;

public sealed class ListWorkflowDefinitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkflowDefinitionsQuery, Result<List<WorkflowDefinitionSummaryDto>>>
{
    public async Task<Result<List<WorkflowDefinitionSummaryDto>>> Handle(ListWorkflowDefinitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.WorkflowDefinitions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.EntityType))
            query = query.Where(d => d.EntityType == request.EntityType);

        if (request.IsActive is { } isActive)
            query = query.Where(d => d.IsActive == isActive);

        var items = await (
            from d in query
            orderby d.Key, d.CreatedAt descending
            select new WorkflowDefinitionSummaryDto(
                d.Id, d.Key, d.Name, d.Description, d.EntityType, d.IsActive,
                dbContext.WorkflowStepDefinitions.Count(s => s.WorkflowDefinitionId == d.Id), d.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
