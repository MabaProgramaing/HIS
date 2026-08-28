using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankTransfer;

/// <summary>Moves money between two of the system's own <see cref="GreenLand.Domain.Entities.Billing.BankAccount"/>s
/// (spec §31 Transfers) -- both sides stay inside the bank/cash subledger, unlike a Deposit/Withdrawal
/// whose other side is an arbitrary GL account. Posts Dr the destination account's GL account, Cr the
/// source account's GL account, and records one <see cref="GreenLand.Domain.Entities.Billing.BankTransaction"/>
/// on each side sharing the same Journal Entry, so each bank account's own history reads correctly.</summary>
public sealed record RecordBankTransferCommand(
    Guid FromBankAccountId,
    Guid ToBankAccountId,
    Guid FiscalPeriodId,
    DateOnly TransactionDate,
    decimal Amount,
    string? Description,
    string? ReferenceNumber)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-transactions:write";
}
