using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SuccessionPlanning.DTOs;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.GetSuccessionPlanById;

public sealed record GetSuccessionPlanByIdQuery(Guid Id) : IQuery<Result<SuccessionPlanDto>>, IRequirePermission
{
    public string PermissionCode => "hr:succession-planning:read";
}
