using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Payslips.Commands.AddManualPayslipLine;

/// <summary>The only way a <see cref="Domain.Entities.Hr.PayrollComponent.RequiresManualAmountPerRun"/>
/// component (or a <see cref="Domain.Entities.Hr.PayrollSourceEventType.LeaveEncashment"/> line, which has
/// no period-based automatic trigger) ever gets a real amount -- HR keys it in per employee per run, while
/// the payslip is still editable. When the component is the Leave Encashment one, also posts the real
/// <see cref="Domain.Entities.Hr.LeaveLedgerEntryType.Encashment"/> ledger entry via the existing
/// <c>LeaveLedgerPoster</c> -- the real completion of what Phase 7 deliberately left for this phase.</summary>
public sealed record AddManualPayslipLineCommand(
    Guid PayslipId, Guid PayrollComponentId, decimal Amount, Guid? LeaveTypeId, decimal? EncashedDays)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:payslips:write";
}
