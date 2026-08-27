using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Instances.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Instances.Queries.ListWorkflowInstances;

public sealed class ListWorkflowInstancesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkflowInstancesQuery, Result<PagedResult<WorkflowInstanceSummaryDto>>>
{
    public async Task<Result<PagedResult<WorkflowInstanceSummaryDto>>> Handle(
        ListWorkflowInstancesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PlatformWorkflowInstances.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.DefinitionCode))
        {
            var code = request.DefinitionCode.Trim().ToLowerInvariant();
            query = query.Where(i => i.DefinitionCode == code);
        }

        if (request.Status is not null)
            query = query.Where(i => i.Status == request.Status);

        var totalCount = await query.CountAsync(cancellationToken);

        // Guid v7 ids are time-ordered, so ordering by Id gives newest-first chronology and
        // stays translatable on SQLite (which cannot ORDER BY DateTimeOffset).
        var page = await query
            .OrderByDescending(i => i.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Join(dbContext.PlatformWorkflowDefinitions.AsNoTracking(),
                instance => instance.WorkflowDefinitionId,
                definition => definition.Id,
                (instance, definition) => new { instance, definition.Name })
            .Join(dbContext.AppUsers.AsNoTracking(),
                x => x.instance.InitiatorId,
                user => user.Id,
                (x, user) => new { x.instance, x.Name, user.Username })
            .ToListAsync(cancellationToken);

        var items = page.Select(x => new WorkflowInstanceSummaryDto(
            x.instance.Id, x.instance.DefinitionCode, x.Name,
            x.instance.SourceModule, x.instance.SourceEntityType, x.instance.SourceEntityId,
            x.instance.Status.ToString(), x.instance.CurrentStepKey, x.Username,
            x.instance.StartedAt, x.instance.CompletedAt)).ToList();

        return Result.Success(new PagedResult<WorkflowInstanceSummaryDto>(
            items, totalCount, request.PageNumber, request.PageSize));
    }
}
