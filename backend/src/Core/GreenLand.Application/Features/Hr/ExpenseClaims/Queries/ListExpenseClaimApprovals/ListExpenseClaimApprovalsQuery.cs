using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Queries.ListExpenseClaimApprovals;

public sealed record ListExpenseClaimApprovalsQuery(Guid ExpenseClaimId) : IQuery<Result<List<ExpenseClaimApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:expense-claims:read";
}
