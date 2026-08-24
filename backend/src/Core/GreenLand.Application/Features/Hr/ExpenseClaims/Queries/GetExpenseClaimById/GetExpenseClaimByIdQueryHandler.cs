using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Queries.GetExpenseClaimById;

public sealed class GetExpenseClaimByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetExpenseClaimByIdQuery, Result<ExpenseClaimDto>>
{
    public async Task<Result<ExpenseClaimDto>> Handle(GetExpenseClaimByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from c in dbContext.ExpenseClaims.AsNoTracking()
            where c.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            join cc in dbContext.CostCenters.AsNoTracking() on c.CostCenterId equals cc.Id into costCenterJoin
            from cc in costCenterJoin.DefaultIfEmpty()
            select new ExpenseClaimDto(
                c.Id, c.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, c.ClaimNumber, c.Currency,
                c.CostCenterId, cc == null ? null : cc.Name, c.TotalAmount, c.Status.ToString(),
                c.CurrentStage == null ? null : c.CurrentStage.ToString(), c.ReimbursementStatus.ToString(),
                c.ReimbursedAt, c.RejectionReason, c.CancellationReason, c.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ExpenseClaimDto>(Error.NotFound("ExpenseClaim.NotFound", $"Expense claim '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
