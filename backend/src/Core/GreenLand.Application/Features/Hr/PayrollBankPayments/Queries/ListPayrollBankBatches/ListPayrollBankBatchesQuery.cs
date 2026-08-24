using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollBankPayments.DTOs;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Queries.ListPayrollBankBatches;

public sealed record ListPayrollBankBatchesQuery(Guid? PayrollRunId) : IQuery<Result<List<PayrollBankBatchDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:bank-payments:read";
}
