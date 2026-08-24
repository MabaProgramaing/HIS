using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances.DTOs;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Queries.ListLeaveBalances;

public sealed record ListLeaveBalancesQuery(Guid? EmployeeId, Guid? LeaveTypeId, int? PolicyYear)
    : IQuery<Result<IReadOnlyList<LeaveBalanceDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-balances:read";
}
