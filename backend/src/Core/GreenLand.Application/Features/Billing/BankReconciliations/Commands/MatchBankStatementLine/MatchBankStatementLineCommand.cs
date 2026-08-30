using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.MatchBankStatementLine;

/// <summary>Links one statement line to one or more of the system's own
/// <see cref="GreenLand.Domain.Entities.Billing.BankTransaction"/>s it corresponds to (spec §34
/// Manual Matching, one-to-many -- several transactions clearing together as a single bank line).
/// The transactions' combined signed effect on the account (positive for Deposit/TransferIn,
/// negative for Withdrawal/TransferOut) must equal the statement line's own signed <c>Amount</c>
/// exactly.</summary>
public sealed record MatchBankStatementLineCommand(Guid BankReconciliationId, Guid StatementLineId, IReadOnlyList<Guid> BankTransactionIds)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:write";
}
