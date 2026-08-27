using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.AddBankStatementLine;

/// <summary>Adds one manually-entered line from the real bank statement to an in-progress
/// reconciliation. <see cref="Amount"/> is signed from the bank's own point of view -- positive for
/// a deposit/credit, negative for a withdrawal/debit.</summary>
public sealed record AddBankStatementLineCommand(
    Guid BankReconciliationId,
    DateOnly TransactionDate,
    string? Description,
    decimal Amount,
    string? ReferenceNumber)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:write";
}
