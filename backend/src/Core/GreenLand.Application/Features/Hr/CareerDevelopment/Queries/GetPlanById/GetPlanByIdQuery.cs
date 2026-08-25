using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GetPlanById;

public sealed record GetPlanByIdQuery(Guid Id) : IQuery<Result<CareerDevelopmentPlanDto>>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:read";
}
