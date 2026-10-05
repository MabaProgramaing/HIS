using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A persistent in-app notification produced by the platform (task assignment, workflow outcome,
/// or an explicit Notification step). Carries display-safe text only — never sensitive source
/// payloads (spec §50) — plus a deep link back to the owning screen.
/// </summary>
public sealed class WorkflowNotification : AuditableEntity
{
    public Guid RecipientId { get; private set; }

    public string Title { get; private set; } = null!;

    public string Body { get; private set; } = null!;

    /// <summary>Message key for the title (see <see cref="NotificationKeys"/>); null when the title has no template.</summary>
    public string? TitleKey { get; private set; }

    /// <summary>Message key for the body; null when the body is authored text, such as a task title.</summary>
    public string? BodyKey { get; private set; }

    /// <summary>The keys' parameters as <c>{"text":{...},"values":{...}}</c> JSON.</summary>
    public string? MessageParams { get; private set; }

    /// <summary>Coarse grouping for filtering and future digest policy (e.g. "task-assigned", "workflow-outcome").</summary>
    public string Category { get; private set; } = null!;

    public Guid? WorkflowInstanceId { get; private set; }

    public Guid? TaskId { get; private set; }

    public string? DeepLink { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    private WorkflowNotification()
    {
    }

    public static WorkflowNotification Create(
        Guid recipientId,
        string title,
        string body,
        string category,
        Guid? workflowInstanceId = null,
        Guid? taskId = null,
        string? deepLink = null)
    {
        if (recipientId == Guid.Empty)
            throw new ArgumentException("Recipient is required.", nameof(recipientId));

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));

        if (string.IsNullOrWhiteSpace(body))
            throw new ArgumentException("Body is required.", nameof(body));

        if (string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Category is required.", nameof(category));

        return new WorkflowNotification
        {
            RecipientId = recipientId,
            Title = title.Trim(),
            Body = body.Trim(),
            Category = category.Trim(),
            WorkflowInstanceId = workflowInstanceId,
            TaskId = taskId,
            DeepLink = string.IsNullOrWhiteSpace(deepLink) ? null : deepLink.Trim(),
        };
    }

    /// <summary>Attaches the message keys a client renders in the reader's language; the English stays as the fallback.</summary>
    public void Localize(NotificationKeys? keys)
    {
        if (keys is null)
            return;

        TitleKey = string.IsNullOrWhiteSpace(keys.TitleKey) ? null : keys.TitleKey.Trim();
        BodyKey = string.IsNullOrWhiteSpace(keys.BodyKey) ? null : keys.BodyKey.Trim();
        MessageParams = keys.ParamsJson();
    }

    public void MarkRead(DateTimeOffset readAt)
    {
        ReadAt ??= readAt;
    }
}
