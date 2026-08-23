using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Audit.DTOs;

namespace GreenLand.Application.Features.Shared.Audit.Queries.GetAuditEvents;

public sealed record GetAuditEventsQuery(
    string? EventType = null,
    Guid? ActorUserId = null,
    Guid? SubjectUserId = null,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<Result<PagedResult<AuditEventDto>>>, IRequirePermission
{
    public string PermissionCode => "admin:audit:read";
}
