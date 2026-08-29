using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.ImportBankStatementLines;

/// <summary>Bulk-imports statement lines from a file (spec §35), reusing the exact same
/// <c>BankReconciliation.AddStatementLine</c> validation the manual-entry path uses for each row --
/// all-or-nothing: if any row fails to parse or fails that validation, nothing is persisted.</summary>
public sealed record ImportBankStatementLinesCommand(Guid BankReconciliationId, string CsvContent) : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:write";
}
