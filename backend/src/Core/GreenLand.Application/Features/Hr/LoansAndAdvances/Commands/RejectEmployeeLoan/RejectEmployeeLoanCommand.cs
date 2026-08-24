using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.RejectEmployeeLoan;

public sealed record RejectEmployeeLoanCommand(Guid Id, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:loans:write";
}
