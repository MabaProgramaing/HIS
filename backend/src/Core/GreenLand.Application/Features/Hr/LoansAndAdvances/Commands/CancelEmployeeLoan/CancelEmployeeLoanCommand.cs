using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.CancelEmployeeLoan;

public sealed record CancelEmployeeLoanCommand(Guid Id, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:loans:write";
}
