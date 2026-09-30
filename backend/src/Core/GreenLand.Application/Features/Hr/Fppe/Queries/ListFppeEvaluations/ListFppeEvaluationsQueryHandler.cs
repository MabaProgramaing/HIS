using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Fppe.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Fppe.Queries.ListFppeEvaluations;

public sealed class ListFppeEvaluationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListFppeEvaluationsQuery, Result<PagedResult<FppeEvaluationDto>>>
{
    public async Task<Result<PagedResult<FppeEvaluationDto>>> Handle(ListFppeEvaluationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.FppeEvaluations.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(f => f.EmployeeId == request.EmployeeId);

        var joined =
            from f in query
            join e in dbContext.Employees.AsNoTracking() on f.EmployeeId equals e.Id
            join r in dbContext.Employees.AsNoTracking() on f.ReviewerId equals r.Id
            orderby f.PeriodStart descending, f.Id
            select new { f, e, r };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new FppeEvaluationDto(
                x.f.Id, x.f.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.f.Reason.ToString(), x.f.RelatedPrivilegeRequestId,
                x.f.PeriodStart, x.f.PeriodEnd, x.f.ReviewerId, x.r.Name.FirstName + " " + x.r.Name.LastName, x.f.RequiredCases, x.f.CasesReviewed,
                x.f.Results, x.f.Conditions, x.f.Status.ToString(), x.f.FinalDecision.ToString(), x.f.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<FppeEvaluationDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
