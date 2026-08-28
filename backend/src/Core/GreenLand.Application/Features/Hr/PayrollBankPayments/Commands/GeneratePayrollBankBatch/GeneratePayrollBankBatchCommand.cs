using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.GeneratePayrollBankBatch;

/// <summary>Spec §57's Bank Payment step -- generates one payment line per non-voided/non-reversed
/// <see cref="Domain.Entities.Hr.Payslip"/> in a locked run and advances the run to BankPaymentGenerated.
/// Stops at a correct, exportable batch -- no real bank file format transmission (no real bank to test
/// against).
///
/// <paramref name="FacilityBankAccountId"/> is spec §129's "Bank Accounts" fix -- required, resolved against
/// an active <see cref="Domain.Entities.Hr.FacilityBankAccount"/> belonging to the run's own facility (a run
/// with no facility cannot resolve one), replacing the previous free-text bank name input.
/// <see cref="Domain.Entities.Hr.PayrollBankBatch.BankName"/> is populated as a snapshot of that account's
/// bank name at generation time, the same snapshot-for-history principle already used for
/// <see cref="Domain.Entities.Hr.PayrollBankPaymentLine.BankAccountNumberSnapshot"/>.
///
/// <paramref name="BatchNumber"/> is optional (spec §129 "Numbering Sequences") -- when null/empty, an
/// auto-generated one is resolved via <see cref="NumberingSequences.NumberingSequenceResolver"/> scoped to the
/// run's facility (falling back to a company-wide sequence).</summary>
public sealed record GeneratePayrollBankBatchCommand(Guid PayrollRunId, string? BatchNumber, Guid FacilityBankAccountId)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:bank-payments:write";

    public string EntityName => "PayrollBankBatch";
}
