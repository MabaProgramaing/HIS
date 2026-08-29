using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.RejectExpenseClaim;

public sealed record RejectExpenseClaimCommand(Guid Id, Guid ApproverId, string Reason)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:expense-claims:write";
}
