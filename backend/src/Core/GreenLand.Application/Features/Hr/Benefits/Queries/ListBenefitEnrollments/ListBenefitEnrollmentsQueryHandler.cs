using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.ListBenefitEnrollments;

public sealed class ListBenefitEnrollmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBenefitEnrollmentsQuery, Result<PagedResult<BenefitEnrollmentDto>>>
{
    public async Task<Result<PagedResult<BenefitEnrollmentDto>>> Handle(ListBenefitEnrollmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.BenefitEnrollments.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(e => e.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(e => e.Status == request.Status);

        var joined =
            from en in query
            join e in dbContext.Employees.AsNoTracking() on en.EmployeeId equals e.Id
            join p in dbContext.BenefitPlans.AsNoTracking() on en.BenefitPlanId equals p.Id
            join d in dbContext.EmployeeDependents.AsNoTracking() on en.DependentId equals d.Id into dependentJoin
            from d in dependentJoin.DefaultIfEmpty()
            orderby en.CreatedAt descending, en.Id
            select new { en, e, p, d };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new BenefitEnrollmentDto(
                x.en.Id, x.en.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.en.BenefitPlanId, x.p.Name,
                x.en.DependentId, x.d == null ? null : x.d.FullName, x.en.EffectiveFrom, x.en.EffectiveTo,
                x.en.EmployerCostOverride, x.en.EmployeeCostOverride, x.en.Status.ToString(), x.en.TerminationReason, x.en.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<BenefitEnrollmentDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
