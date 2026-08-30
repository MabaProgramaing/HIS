using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.ApproveExpenseClaim;

public sealed record ApproveExpenseClaimCommand(Guid Id, Guid ApproverId, string? Comments)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:expense-claims:write";
}
