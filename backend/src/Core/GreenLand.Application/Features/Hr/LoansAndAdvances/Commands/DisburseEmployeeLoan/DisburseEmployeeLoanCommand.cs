using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.DisburseEmployeeLoan;

public sealed record DisburseEmployeeLoanCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:loans:write";
}
