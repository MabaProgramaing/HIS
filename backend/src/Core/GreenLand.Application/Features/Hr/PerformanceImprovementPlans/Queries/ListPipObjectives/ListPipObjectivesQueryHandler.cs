using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.ListPipObjectives;

public sealed class ListPipObjectivesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPipObjectivesQuery, Result<List<PipObjectiveDto>>>
{
    public async Task<Result<List<PipObjectiveDto>>> Handle(ListPipObjectivesQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.PipObjectives.AsNoTracking()
            .Where(o => o.PlanId == request.PlanId)
            .OrderBy(o => o.TargetDate)
            .Select(o => new PipObjectiveDto(o.Id, o.PlanId, o.Description, o.TargetDate, o.Status.ToString(), o.CompletedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
