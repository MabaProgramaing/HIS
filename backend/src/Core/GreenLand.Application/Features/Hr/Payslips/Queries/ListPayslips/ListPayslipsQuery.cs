using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.DTOs;

namespace GreenLand.Application.Features.Hr.Payslips.Queries.ListPayslips;

public sealed record ListPayslipsQuery(Guid? PayrollRunId, Guid? EmployeeId) : IQuery<Result<IReadOnlyList<PayslipDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:payslips:read";
}
