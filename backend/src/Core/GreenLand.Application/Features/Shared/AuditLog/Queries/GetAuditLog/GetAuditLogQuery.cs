using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AuditLog.DTOs;

namespace GreenLand.Application.Features.Shared.AuditLog.Queries.GetAuditLog;

public sealed record GetAuditLogQuery(
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    Guid? UserId = null,
    string? EntityName = null,
    string? Action = null,
    Guid? AfterId = null,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<AuditLogDto>>>, IRequirePermission
{
    public string PermissionCode => "audit:log:read";
}
