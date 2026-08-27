using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.RecordPettyCashExpense;

/// <summary>Records a voucher for money spent out of the fund (spec §29 Expense). Deliberately posts
/// no Journal Entry -- an imprest fund's expenses only reach the GL once reimbursed by a
/// <c>ReplenishPettyCashFundCommand</c>, which is what <see cref="ExpenseAccountId"/> is for (the
/// GL expense account this voucher will eventually be charged to at that point).</summary>
public sealed record RecordPettyCashExpenseCommand(
    Guid FundId,
    DateOnly TransactionDate,
    decimal Amount,
    Guid ExpenseAccountId,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:petty-cash:write";
}
