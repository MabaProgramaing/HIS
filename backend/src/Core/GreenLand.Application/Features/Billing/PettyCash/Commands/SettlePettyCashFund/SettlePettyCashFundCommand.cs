using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.SettlePettyCashFund;

/// <summary>Closes a fund for good (spec §29 Settlement): returns whatever cash remains in the box
/// back to a real bank/cash account and deactivates the fund. Requires every Expense to have already
/// been reimbursed via a Replenishment first -- settling with vouchers still outstanding would leave
/// them permanently unrecorded in the GL.</summary>
public sealed record SettlePettyCashFundCommand(Guid FundId, Guid FiscalPeriodId, DateOnly SettlementDate, Guid DestinationAccountId, string? Description)
    : ICommand<Result<Guid?>>, IRequirePermission
{
    public string PermissionCode => "billing:petty-cash:write";
}
