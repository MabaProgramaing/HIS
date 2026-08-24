using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaimLines;

public sealed class ListExpenseClaimLinesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListExpenseClaimLinesQuery, Result<List<ExpenseClaimLineDto>>>
{
    public async Task<Result<List<ExpenseClaimLineDto>>> Handle(ListExpenseClaimLinesQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.ExpenseClaimLines.AsNoTracking()
            .Where(l => l.ExpenseClaimId == request.ExpenseClaimId)
            .OrderBy(l => l.CreatedAt)
            .Select(l => new ExpenseClaimLineDto(l.Id, l.ExpenseClaimId, l.Category.ToString(), l.Amount, l.Currency, l.Description))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
