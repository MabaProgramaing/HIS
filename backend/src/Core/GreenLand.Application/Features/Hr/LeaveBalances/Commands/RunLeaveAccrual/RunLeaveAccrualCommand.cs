using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Commands.RunLeaveAccrual;

public sealed record RunLeaveAccrualCommand(Guid EmployeeId, DateOnly AsOfDate) : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-balances:write";
}
