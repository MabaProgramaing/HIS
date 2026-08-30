using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.MarkPayrollBankPaymentLinePaid;

public sealed record MarkPayrollBankPaymentLinePaidCommand(Guid PayrollBankPaymentLineId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:bank-payments:write";

    public string EntityName => "PayrollBankPaymentLine";

    public string? EntityId => PayrollBankPaymentLineId.ToString();
}
