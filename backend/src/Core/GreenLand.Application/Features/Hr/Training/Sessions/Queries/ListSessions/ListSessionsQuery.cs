using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Training.Sessions.Queries.ListSessions;

public sealed record ListSessionsQuery(Guid? CourseId, TrainingSessionStatus? Status, TrainingDeliveryMode? DeliveryMode, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<TrainingSessionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:training:read";
}
