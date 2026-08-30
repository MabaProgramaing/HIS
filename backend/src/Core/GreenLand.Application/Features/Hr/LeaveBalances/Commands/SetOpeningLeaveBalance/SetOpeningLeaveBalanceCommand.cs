using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Commands.SetOpeningLeaveBalance;

/// <summary>P2 gap-analysis finding (spec §48): there was no way, even one record at a time, to give a
/// migrated-in employee a nonzero starting leave balance -- <see cref="LeaveLedgerPoster.GetOrCreateBalanceAsync"/>
/// always creates a fresh balance at zero, and <see cref="Domain.Entities.Hr.LeaveBalance.Apply"/> structurally
/// refuses an <see cref="Domain.Entities.Hr.LeaveLedgerEntryType.OpeningBalance"/> movement. Fails if a
/// balance already exists for this employee/leave type/year -- an opening balance is a one-time starting
/// point, not a repeatable adjustment (use the existing manual-adjustment command for corrections after the
/// fact).</summary>
public sealed record SetOpeningLeaveBalanceCommand(
    Guid EmployeeId, Guid LeaveTypeId, int PolicyYear, decimal OpeningBalance, DateOnly EffectiveDate, string? Notes)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-balances:write";
}
