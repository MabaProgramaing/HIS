using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.DTOs;

namespace GreenLand.Application.Features.Hr.Payslips.Queries.GetPayslipById;

public sealed record GetPayslipByIdQuery(Guid Id) : IQuery<Result<PayslipDto>>, IRequirePermission
{
    public string PermissionCode => "hr:payslips:read";
}
