using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SuccessionPlanning.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.ListSuccessionCandidates;

public sealed class ListSuccessionCandidatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSuccessionCandidatesQuery, Result<PagedResult<SuccessionCandidateDto>>>
{
    public async Task<Result<PagedResult<SuccessionCandidateDto>>> Handle(
        ListSuccessionCandidatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SuccessionCandidates.AsNoTracking();

        if (request.PlanId is not null)
            query = query.Where(c => c.PlanId == request.PlanId);

        if (request.EmployeeId is not null)
            query = query.Where(c => c.EmployeeId == request.EmployeeId);

        if (request.ReadinessLevel is not null)
            query = query.Where(c => c.ReadinessLevel == request.ReadinessLevel);

        if (request.PotentialRating is not null)
            query = query.Where(c => c.PotentialRating == request.PotentialRating);

        if (request.RetentionRisk is not null)
            query = query.Where(c => c.RetentionRisk == request.RetentionRisk);

        var joined =
            from c in query
            join plan in dbContext.SuccessionPlans.AsNoTracking() on c.PlanId equals plan.Id
            join pos in dbContext.Positions.AsNoTracking() on plan.PositionId equals pos.Id
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            orderby c.CreatedAt descending, c.Id
            select new SuccessionCandidateDto(
                c.Id, c.PlanId, plan.PositionId, pos.Code, c.EmployeeId, e.Name.FirstName + " " + e.Name.LastName,
                c.ReadinessLevel.ToString(), c.PotentialRating.ToString(), c.RetentionRisk.ToString(), c.DevelopmentNeeds, c.CreatedAt);

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<SuccessionCandidateDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
