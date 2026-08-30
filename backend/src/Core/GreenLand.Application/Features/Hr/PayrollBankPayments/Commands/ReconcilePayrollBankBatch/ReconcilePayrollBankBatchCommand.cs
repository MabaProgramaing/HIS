using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Commands.ReconcilePayrollBankBatch;

public sealed record ReconcilePayrollBankBatchCommand(Guid PayrollBankBatchId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:bank-payments:write";

    public string EntityName => "PayrollBankBatch";

    public string? EntityId => PayrollBankBatchId.ToString();
}
