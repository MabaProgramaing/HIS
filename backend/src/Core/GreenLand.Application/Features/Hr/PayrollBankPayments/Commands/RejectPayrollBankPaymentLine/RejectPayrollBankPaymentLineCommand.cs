using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.RejectPayrollBankPaymentLine;

public sealed record RejectPayrollBankPaymentLineCommand(Guid PayrollBankPaymentLineId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:bank-payments:write";
}
