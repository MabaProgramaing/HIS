using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A user's email opt-out for one notification category (spec §35). In-app persistence is never
/// suppressible, and escalation/critical categories override preferences by policy in the notifier.
/// </summary>
public sealed class WorkflowNotificationPreference : AuditableEntity
{
    public Guid UserId { get; private set; }

    public string Category { get; private set; } = null!;

    public bool EmailEnabled { get; private set; }

    private WorkflowNotificationPreference()
    {
    }

    public static WorkflowNotificationPreference Create(Guid userId, string category, bool emailEnabled)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User is required.", nameof(userId));

        if (string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Category is required.", nameof(category));

        return new WorkflowNotificationPreference
        {
            UserId = userId,
            Category = category.Trim().ToLowerInvariant(),
            EmailEnabled = emailEnabled,
        };
    }

    public void SetEmailEnabled(bool enabled) => EmailEnabled = enabled;
}
