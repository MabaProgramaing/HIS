using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.DTOs;

namespace GreenLand.Application.Features.Hr.Payslips.Queries.ListPayslipLines;

public sealed record ListPayslipLinesQuery(Guid PayslipId) : IQuery<Result<List<PayslipLineDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:payslips:read";
}
