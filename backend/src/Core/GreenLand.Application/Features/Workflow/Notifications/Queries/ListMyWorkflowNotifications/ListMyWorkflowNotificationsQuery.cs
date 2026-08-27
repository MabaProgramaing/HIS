using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Notifications.DTOs;

namespace GreenLand.Application.Features.Workflow.Notifications.Queries.ListMyWorkflowNotifications;

public sealed record ListMyWorkflowNotificationsQuery(bool UnreadOnly, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<WorkflowNotificationDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:notifications:read";
}
