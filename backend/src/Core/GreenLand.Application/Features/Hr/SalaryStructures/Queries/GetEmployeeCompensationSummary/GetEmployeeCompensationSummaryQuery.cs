using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SalaryStructures.DTOs;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Queries.GetEmployeeCompensationSummary;

public sealed record GetEmployeeCompensationSummaryQuery(Guid EmployeeId) : IQuery<Result<EmployeeCompensationSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:read";
}
