using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A user's channel choices for one notification category (spec §35; HIS-066 adds the in-app
/// switch for the alert categories). A workflow notification is always persisted in-app; the alert
/// handlers (HIS-041/057) honour <see cref="InAppEnabled"/>, and escalation stays locked on by policy.
/// </summary>
public sealed class WorkflowNotificationPreference : AuditableEntity
{
    public Guid UserId { get; private set; }

    public string Category { get; private set; } = null!;

    public bool EmailEnabled { get; private set; }

    /// <summary>Whether the category reaches this person's in-app inbox at all (HIS-066). Default on.</summary>
    public bool InAppEnabled { get; private set; } = true;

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

    public void SetInAppEnabled(bool enabled) => InAppEnabled = enabled;
}
