using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.ListBenefitPlans;

public sealed class ListBenefitPlansQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBenefitPlansQuery, Result<PagedResult<BenefitPlanDto>>>
{
    public async Task<Result<PagedResult<BenefitPlanDto>>> Handle(ListBenefitPlansQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.BenefitPlans.AsNoTracking();

        if (request.PlanType is not null)
            query = query.Where(p => p.PlanType == request.PlanType);

        if (request.IsActive is not null)
            query = query.Where(p => p.IsActive == request.IsActive);

        query = query.OrderBy(p => p.Name).ThenBy(p => p.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(p => new BenefitPlanDto(p.Id, p.Code, p.Name, p.PlanType.ToString(), p.EmployerCost, p.EmployeeCost, p.Description, p.AllowsDependents, p.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<BenefitPlanDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
