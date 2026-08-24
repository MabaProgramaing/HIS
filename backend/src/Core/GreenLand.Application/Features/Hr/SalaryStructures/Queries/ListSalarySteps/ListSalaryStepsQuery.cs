using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SalaryStructures.DTOs;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Queries.ListSalarySteps;

public sealed record ListSalaryStepsQuery(Guid SalaryBandId) : IQuery<Result<List<SalaryStepDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:read";
}
