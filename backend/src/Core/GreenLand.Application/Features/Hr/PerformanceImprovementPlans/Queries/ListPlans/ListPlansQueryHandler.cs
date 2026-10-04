using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.ListPlans;

public sealed class ListPlansQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPlansQuery, Result<PagedResult<PerformanceImprovementPlanDto>>>
{
    public async Task<Result<PagedResult<PerformanceImprovementPlanDto>>> Handle(ListPlansQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PerformanceImprovementPlans.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(p => p.EmployeeId == request.EmployeeId);

        if (request.Outcome is not null)
            query = query.Where(p => p.Outcome == request.Outcome);

        var joined =
            from p in query
            join e in dbContext.Employees.AsNoTracking() on p.EmployeeId equals e.Id
            join m in dbContext.Employees.AsNoTracking() on p.ManagerId equals m.Id
            join hr in dbContext.Employees.AsNoTracking() on p.HrRepresentativeId equals hr.Id into hrJoin
            from hr in hrJoin.DefaultIfEmpty()
            orderby p.CreatedAt descending, p.Id
            select new { p, e, m, hr };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new PerformanceImprovementPlanDto(
                x.p.Id, x.p.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.p.ManagerId,
                x.m.Name.FirstName + " " + x.m.Name.LastName, x.p.HrRepresentativeId,
                x.hr == null ? null : x.hr.Name.FirstName + " " + x.hr.Name.LastName, x.p.Issue,
                x.p.ExpectedImprovement, x.p.SupportProvided, x.p.StartDate, x.p.EndDate, x.p.Outcome.ToString(),
                x.p.ClosedAt, x.p.ClosureNotes, x.p.CreatedAt, Array.Empty<PipObjectiveDto>()))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<PerformanceImprovementPlanDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
