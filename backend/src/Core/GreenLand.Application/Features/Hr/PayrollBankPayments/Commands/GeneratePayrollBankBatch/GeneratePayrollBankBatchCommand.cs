using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.GeneratePayrollBankBatch;

/// <summary>Spec §57's Bank Payment step -- generates one payment line per non-voided/non-reversed
/// <see cref="Domain.Entities.Hr.Payslip"/> in a locked run and advances the run to BankPaymentGenerated.
/// Stops at a correct, exportable batch -- no real bank file format transmission (no real bank to test
/// against).</summary>
public sealed record GeneratePayrollBankBatchCommand(Guid PayrollRunId, string BatchNumber, string? BankName)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:bank-payments:write";
}
