using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A notification template identity: stable code + channel + locale (NTF-TPL-001). Executable
/// content lives in versions; published versions are immutable (NTF-TPL-005).
/// </summary>
public sealed class WorkflowNotificationTemplate : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public WorkflowNotificationChannel Channel { get; private set; }

    public string Locale { get; private set; } = null!;

    public string? Description { get; private set; }

    private WorkflowNotificationTemplate()
    {
    }

    public static WorkflowNotificationTemplate Create(
        string code,
        WorkflowNotificationChannel channel,
        string locale,
        string? description)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(locale))
            throw new ArgumentException("Locale is required.", nameof(locale));

        return new WorkflowNotificationTemplate
        {
            Code = code.Trim().ToUpperInvariant(),
            Channel = channel,
            Locale = locale.Trim().ToLowerInvariant(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
        };
    }
}
