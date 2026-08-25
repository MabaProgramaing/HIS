using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Goals.DTOs;

namespace GreenLand.Application.Features.Hr.Goals.Queries.ListGoalProgressUpdates;

public sealed record ListGoalProgressUpdatesQuery(Guid GoalId) : IQuery<Result<List<GoalProgressUpdateDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:goals:read";
}
