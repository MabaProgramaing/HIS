using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.GeneratePayrollJournalEntry;

/// <summary>Spec §58's Accounting Integration -- a correct, queryable/exportable journal a human keys
/// into a real GL, not an actual posted transaction (no GL/accounting system exists anywhere in this
/// build). Journals every Earning component (debit, its mapped account or an UNMAPPED fallback) and every
/// Deduction component (credit, same mapping rule), plus one balancing "Net Pay Payable" credit line --
/// deliberately not Employer Contributions, which would need a second payable account this build has no
/// honest way to determine per contribution type.</summary>
public sealed record GeneratePayrollJournalEntryCommand(Guid PayrollRunId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-accounting:write";
}
