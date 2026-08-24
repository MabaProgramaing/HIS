using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollBankPayments.DTOs;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Queries.ListPayrollBankPaymentLines;

public sealed record ListPayrollBankPaymentLinesQuery(Guid PayrollBankBatchId) : IQuery<Result<List<PayrollBankPaymentLineDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:bank-payments:read";
}
