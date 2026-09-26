using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaims;

public sealed class ListExpenseClaimsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListExpenseClaimsQuery, Result<PagedResult<ExpenseClaimDto>>>
{
    public async Task<Result<PagedResult<ExpenseClaimDto>>> Handle(ListExpenseClaimsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ExpenseClaims.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(c => c.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        var joined =
            from c in query
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            join cc in dbContext.CostCenters.AsNoTracking() on c.CostCenterId equals cc.Id into costCenterJoin
            from cc in costCenterJoin.DefaultIfEmpty()
            orderby c.CreatedAt descending, c.Id
            select new { c, e, cc };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new ExpenseClaimDto(
                x.c.Id, x.c.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.c.ClaimNumber, x.c.Currency,
                x.c.CostCenterId, x.cc == null ? null : x.cc.Name, x.c.TotalAmount, x.c.Status.ToString(),
                x.c.CurrentStage == null ? null : x.c.CurrentStage.ToString(), x.c.ReimbursementStatus.ToString(),
                x.c.ReimbursedAt, x.c.RejectionReason, x.c.CancellationReason, x.c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<ExpenseClaimDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
