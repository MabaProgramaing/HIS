using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaims;

public sealed record ListExpenseClaimsQuery(Guid? EmployeeId, ExpenseClaimStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<ExpenseClaimDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:expense-claims:read";
}
