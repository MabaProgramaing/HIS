using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.UnmatchBankStatementLine;

public sealed record UnmatchBankStatementLineCommand(Guid BankReconciliationId, Guid StatementLineId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:write";
}
