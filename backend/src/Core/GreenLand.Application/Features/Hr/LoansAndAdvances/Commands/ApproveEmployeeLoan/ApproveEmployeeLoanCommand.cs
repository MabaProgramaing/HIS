using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.ApproveEmployeeLoan;

public sealed record ApproveEmployeeLoanCommand(Guid Id, Guid ApproverId)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:loans:write";
}
