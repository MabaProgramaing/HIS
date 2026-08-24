using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Commands.AdjustLeaveBalance;

/// <summary>A manual HR correction (spec §47's "Negative Balance Policy" is a request-time guard, not
/// a limit on HR's own corrections -- an adjustment can move the balance either direction, deliberately
/// unconstrained by policy, matching how HR-initiated corrections work everywhere else in this build.</summary>
public sealed record AdjustLeaveBalanceCommand(Guid EmployeeId, Guid LeaveTypeId, int PolicyYear, decimal SignedAmount, string Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:leave-balances:write";
}
