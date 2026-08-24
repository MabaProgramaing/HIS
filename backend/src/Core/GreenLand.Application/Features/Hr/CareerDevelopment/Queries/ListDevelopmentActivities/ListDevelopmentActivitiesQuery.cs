using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.ListDevelopmentActivities;

public sealed record ListDevelopmentActivitiesQuery(Guid PlanId) : IQuery<Result<List<DevelopmentActivityDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:read";
}
