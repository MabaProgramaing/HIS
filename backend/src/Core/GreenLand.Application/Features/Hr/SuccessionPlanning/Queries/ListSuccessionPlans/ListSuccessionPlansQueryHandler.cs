using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SuccessionPlanning.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.ListSuccessionPlans;

public sealed class ListSuccessionPlansQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSuccessionPlansQuery, Result<PagedResult<SuccessionPlanDto>>>
{
    public async Task<Result<PagedResult<SuccessionPlanDto>>> Handle(ListSuccessionPlansQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SuccessionPlans.AsNoTracking();

        if (request.PositionId is not null)
            query = query.Where(p => p.PositionId == request.PositionId);

        if (request.RiskOfVacancy is not null)
            query = query.Where(p => p.RiskOfVacancy == request.RiskOfVacancy);

        if (request.IsActive is not null)
            query = query.Where(p => p.IsActive == request.IsActive);

        var joined =
            from p in query
            join pos in dbContext.Positions.AsNoTracking() on p.PositionId equals pos.Id
            join e in dbContext.Employees.AsNoTracking() on p.CurrentHolderEmployeeId equals e.Id into holderJoin
            from e in holderJoin.DefaultIfEmpty()
            orderby p.CreatedAt descending, p.Id
            select new
            {
                p.Id, p.PositionId, pos.Code, p.CurrentHolderEmployeeId,
                CurrentHolderName = e == null ? null : e.Name.FirstName + " " + e.Name.LastName,
                RiskOfVacancy = p.RiskOfVacancy.ToString(), p.Notes, p.IsActive, p.CreatedAt
            };

        var totalCount = await joined.CountAsync(cancellationToken);

        var rows = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(x => new SuccessionPlanDto(
                x.Id, x.PositionId, x.Code, x.CurrentHolderEmployeeId, x.CurrentHolderName,
                x.RiskOfVacancy, x.Notes, x.IsActive, x.CreatedAt, []))
            .ToList();

        return Result.Success(new PagedResult<SuccessionPlanDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
