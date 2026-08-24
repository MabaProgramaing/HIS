using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Queries.GetExpenseClaimById;

public sealed record GetExpenseClaimByIdQuery(Guid Id) : IQuery<Result<ExpenseClaimDto>>, IRequirePermission
{
    public string PermissionCode => "hr:expense-claims:read";
}
