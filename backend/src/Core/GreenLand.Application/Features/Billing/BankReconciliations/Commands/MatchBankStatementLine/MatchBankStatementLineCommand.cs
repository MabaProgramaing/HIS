using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.MatchBankStatementLine;

/// <summary>Links one statement line to the system's own <see cref="GreenLand.Domain.Entities.Billing.BankTransaction"/>
/// it corresponds to (spec §34 Manual Matching, one-to-one only in this slice). The transaction's
/// signed effect on the account (positive for Deposit/TransferIn, negative for Withdrawal/TransferOut)
/// must equal the statement line's own signed <c>Amount</c> exactly.</summary>
public sealed record MatchBankStatementLineCommand(Guid BankReconciliationId, Guid StatementLineId, Guid BankTransactionId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:write";
}
