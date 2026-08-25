using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.ListDevelopmentActivities;

public sealed class ListDevelopmentActivitiesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDevelopmentActivitiesQuery, Result<List<DevelopmentActivityDto>>>
{
    public async Task<Result<List<DevelopmentActivityDto>>> Handle(ListDevelopmentActivitiesQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.DevelopmentActivities.AsNoTracking()
            .Where(a => a.PlanId == request.PlanId)
            .OrderBy(a => a.TargetDate)
            .Select(a => new DevelopmentActivityDto(
                a.Id, a.PlanId, a.Description, a.TrainingCourseId, a.TargetDate, a.Status.ToString(), a.CompletedAt, a.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
