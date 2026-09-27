using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankWithdrawal;

/// <summary>Money leaving a <see cref="GreenLand.Domain.Entities.Billing.BankAccount"/> to outside
/// the bank/cash subledger (spec §31 Withdrawals) -- e.g. a bank fee or a miscellaneous payment not
/// tied to a supplier invoice (that path is <c>RecordSupplierPaymentCommand</c> instead). Posts Dr
/// the caller-chosen offset account, Cr the bank account's own GL account.</summary>
public sealed record RecordBankWithdrawalCommand(
    Guid BankAccountId,
    Guid FiscalPeriodId,
    DateOnly TransactionDate,
    decimal Amount,
    Guid OffsetAccountId,
    string? Description,
    string? ReferenceNumber,
    decimal? ExchangeRate = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-transactions:write";
}
