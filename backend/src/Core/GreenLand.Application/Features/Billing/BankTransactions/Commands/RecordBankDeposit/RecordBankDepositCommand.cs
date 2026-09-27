using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankDeposit;

/// <summary>Money coming into a <see cref="GreenLand.Domain.Entities.Billing.BankAccount"/> from
/// outside the bank/cash subledger (spec §31 Deposits) -- e.g. a cash-sale deposit or a miscellaneous
/// receipt not tied to a customer invoice (that path is <c>RecordCustomerPaymentCommand</c> instead).
/// Posts Dr the bank account's own GL account, Cr the caller-chosen offset account.</summary>
public sealed record RecordBankDepositCommand(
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
