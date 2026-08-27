using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;
using GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaims;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Expenses;

public sealed record EssListMyExpenseClaimsQuery(ExpenseClaimStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ExpenseClaimDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyExpenseClaimsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyExpenseClaimsQuery, Result<PagedResult<ExpenseClaimDto>>>
{
    public async Task<Result<PagedResult<ExpenseClaimDto>>> Handle(EssListMyExpenseClaimsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<ExpenseClaimDto>>(employeeResult.FirstError);

        var query = new ListExpenseClaimsQuery(
            employeeResult.Value.Id, request.Status, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListExpenseClaimsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
