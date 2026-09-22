using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankReconciliations.Import;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.ImportBankStatementLines;

/// <summary>Bulk-imports statement lines from a file (spec §35), reusing the exact same
/// <c>BankReconciliation.AddStatementLine</c> validation the manual-entry path uses for each row --
/// all-or-nothing: if any row fails to parse or fails that validation, nothing is persisted.</summary>
/// <param name="Content">The file's text (CSV) or Base64-encoded bytes (Excel) -- whatever
/// <see cref="Format"/>'s matching <see cref="IBankStatementParser"/> expects.</param>
/// <param name="Format">Which registered <see cref="IBankStatementParser"/> to parse
/// <paramref name="Content"/> with -- "CSV" (the default, for callers predating Excel support) or
/// "Excel".</param>
public sealed record ImportBankStatementLinesCommand(Guid BankReconciliationId, string Content, string Format = "CSV")
    : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:write";
}
