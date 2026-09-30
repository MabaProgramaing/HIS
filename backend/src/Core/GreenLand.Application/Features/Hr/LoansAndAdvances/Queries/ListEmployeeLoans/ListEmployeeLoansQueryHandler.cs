using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LoansAndAdvances.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.ListEmployeeLoans;

public sealed class ListEmployeeLoansQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEmployeeLoansQuery, Result<PagedResult<EmployeeLoanDto>>>
{
    public async Task<Result<PagedResult<EmployeeLoanDto>>> Handle(ListEmployeeLoansQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.EmployeeLoans.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(l => l.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(l => l.Status == request.Status);

        var joined =
            from l in query
            join e in dbContext.Employees.AsNoTracking() on l.EmployeeId equals e.Id
            orderby l.CreatedAt descending, l.Id
            select new { l, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new EmployeeLoanDto(
                x.l.Id, x.l.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.l.LoanType.ToString(),
                x.l.Principal, x.l.InterestRate, x.l.NumberOfInstallments, x.l.TotalRepayable, x.l.MonthlyInstallment,
                x.l.StartDate, x.l.Balance, x.l.Status.ToString(), x.l.Reason, x.l.ApprovedBy, x.l.ApprovedAt,
                x.l.DisbursedAt, x.l.RejectionReason, x.l.CancellationReason, x.l.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<EmployeeLoanDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
