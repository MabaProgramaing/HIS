using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Goals.DTOs;

namespace GreenLand.Application.Features.Hr.Goals.Queries.GetGoalById;

public sealed record GetGoalByIdQuery(Guid Id) : IQuery<Result<PerformanceGoalDto>>, IRequirePermission
{
    public string PermissionCode => "hr:goals:read";
}
