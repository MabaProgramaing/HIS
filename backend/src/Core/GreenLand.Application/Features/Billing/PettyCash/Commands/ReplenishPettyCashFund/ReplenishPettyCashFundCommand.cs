using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.ReplenishPettyCashFund;

/// <summary>Tops a fund back up to cover every outstanding (not-yet-reimbursed) Expense voucher
/// recorded against it (spec §29 Replenishment) -- this is the point an imprest fund's expenses
/// finally reach the GL. Posts one Journal Entry line per distinct expense account (summed across
/// however many vouchers used it), Cr the caller-chosen source account for the total, and marks
/// every reimbursed expense with the resulting <c>PettyCashTransaction</c>'s id.</summary>
public sealed record ReplenishPettyCashFundCommand(
    Guid FundId,
    Guid FiscalPeriodId,
    DateOnly TransactionDate,
    Guid SourceAccountId,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:petty-cash:write";
}
