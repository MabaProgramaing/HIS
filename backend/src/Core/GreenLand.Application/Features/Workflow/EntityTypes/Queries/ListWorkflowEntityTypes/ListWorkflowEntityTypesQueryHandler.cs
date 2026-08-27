using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.EntityTypes.Queries.ListWorkflowEntityTypes;

public sealed class ListWorkflowEntityTypesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkflowEntityTypesQuery, Result<IReadOnlyList<WorkflowEntityTypeDto>>>
{
    public async Task<Result<IReadOnlyList<WorkflowEntityTypeDto>>> Handle(
        ListWorkflowEntityTypesQuery request, CancellationToken cancellationToken)
    {
        var entityTypes = await dbContext.WorkflowEntityTypes.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SourceModule).ThenBy(t => t.DisplayName)
            .Select(t => new WorkflowEntityTypeDto(t.Id, t.SourceModule, t.Code, t.DisplayName))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WorkflowEntityTypeDto>>(entityTypes);
    }
}
