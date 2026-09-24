using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Oppe.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Oppe.Queries.ListOppeEvaluations;

public sealed class ListOppeEvaluationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOppeEvaluationsQuery, Result<PagedResult<OppeEvaluationDto>>>
{
    public async Task<Result<PagedResult<OppeEvaluationDto>>> Handle(ListOppeEvaluationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OppeEvaluations.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(o => o.EmployeeId == request.EmployeeId);

        var joined =
            from o in query
            join e in dbContext.Employees.AsNoTracking() on o.EmployeeId equals e.Id
            join r in dbContext.Employees.AsNoTracking() on o.ReviewerId equals r.Id into rGroup
            from r in rGroup.DefaultIfEmpty()
            orderby o.PeriodStart descending, o.Id
            select new { o, e, r };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new OppeEvaluationDto(
                x.o.Id, x.o.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.o.PeriodStart, x.o.PeriodEnd, x.o.Status.ToString(),
                x.o.OverallResult == null ? null : x.o.OverallResult.ToString(), x.o.ReviewerId,
                x.r == null ? null : x.r.Name.FirstName + " " + x.r.Name.LastName, x.o.ReviewedAt, x.o.MetricsSummary, x.o.Notes, x.o.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<OppeEvaluationDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
