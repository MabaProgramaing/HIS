using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Notifications.Queries.GetMyNotificationPreferences;

/// <summary>Effective per-category email preferences (defaults on; escalation locked on by policy, spec §35).</summary>
public sealed record GetMyNotificationPreferencesQuery()
    : IQuery<Result<IReadOnlyList<WorkflowNotificationPreferenceDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:notifications:read";
}

public sealed record WorkflowNotificationPreferenceDto(string Category, bool EmailEnabled, bool Locked);
