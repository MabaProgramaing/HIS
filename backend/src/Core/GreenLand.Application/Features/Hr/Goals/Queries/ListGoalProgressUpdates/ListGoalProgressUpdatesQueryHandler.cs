using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Goals.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Goals.Queries.ListGoalProgressUpdates;

public sealed class ListGoalProgressUpdatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListGoalProgressUpdatesQuery, Result<List<GoalProgressUpdateDto>>>
{
    public async Task<Result<List<GoalProgressUpdateDto>>> Handle(ListGoalProgressUpdatesQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from p in dbContext.GoalProgressUpdates.AsNoTracking()
            where p.GoalId == request.GoalId
            join u in dbContext.Employees.AsNoTracking() on p.UpdatedById equals u.Id
            orderby p.RecordedAt
            select new GoalProgressUpdateDto(
                p.Id, p.GoalId, p.ProgressPercent, p.Evidence, p.UpdatedById, u.Name.FirstName + " " + u.Name.LastName, p.RecordedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
