using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollRuns.DTOs;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Queries.GetPayrollRunById;

public sealed record GetPayrollRunByIdQuery(Guid Id) : IQuery<Result<PayrollRunDto>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-runs:read";
}
