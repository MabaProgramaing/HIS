using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Goals.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Goals.Queries.ListGoals;

public sealed record ListGoalsQuery(
    Guid? EmployeeId, Guid? CycleId, GoalLevel? Level, PerformanceGoalStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<PerformanceGoalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:goals:read";
}
