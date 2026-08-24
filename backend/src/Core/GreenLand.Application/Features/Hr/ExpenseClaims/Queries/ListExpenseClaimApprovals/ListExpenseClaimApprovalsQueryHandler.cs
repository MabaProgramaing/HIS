using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaimApprovals;

public sealed class ListExpenseClaimApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListExpenseClaimApprovalsQuery, Result<List<ExpenseClaimApprovalDto>>>
{
    public async Task<Result<List<ExpenseClaimApprovalDto>>> Handle(ListExpenseClaimApprovalsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.ExpenseClaimApprovals.AsNoTracking()
            where a.ExpenseClaimId == request.ExpenseClaimId
            join e in dbContext.Employees.AsNoTracking() on a.ApproverId equals e.Id
            orderby a.DecidedAt
            select new ExpenseClaimApprovalDto(
                a.Id, a.ExpenseClaimId, a.Stage.ToString(), a.ApproverId, e.Name.FirstName + " " + e.Name.LastName, a.Decision.ToString(), a.Comments, a.DecidedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
