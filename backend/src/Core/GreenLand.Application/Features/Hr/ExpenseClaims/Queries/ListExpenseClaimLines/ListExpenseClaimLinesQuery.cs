using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaimLines;

public sealed record ListExpenseClaimLinesQuery(Guid ExpenseClaimId) : IQuery<Result<List<ExpenseClaimLineDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:expense-claims:read";
}
