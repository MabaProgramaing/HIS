using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.CreateBankReconciliation;

/// <summary>Starts a new reconciliation session for a bank account against a real bank statement as
/// of <see cref="StatementDate"/> (spec §34). Statement lines are added afterward, one at a time, via
/// <c>AddBankStatementLineCommand</c>.</summary>
public sealed record CreateBankReconciliationCommand(Guid BankAccountId, DateOnly StatementDate, decimal StatementEndingBalance)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:write";
}
