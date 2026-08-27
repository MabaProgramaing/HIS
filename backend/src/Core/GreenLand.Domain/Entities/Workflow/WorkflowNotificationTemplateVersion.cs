using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// One version of a template's subject/body. Variables must be declared up front — rendering
/// substitutes ONLY declared variables (NTF-TPL-002); arbitrary object traversal never exists.
/// </summary>
public sealed class WorkflowNotificationTemplateVersion : AuditableEntity
{
    public Guid TemplateId { get; private set; }

    public int VersionNumber { get; private set; }

    public WorkflowTemplateStatus Status { get; private set; }

    public string Subject { get; private set; } = null!;

    public string Body { get; private set; } = null!;

    /// <summary>Comma-separated whitelist of variable names allowed in {{placeholders}}.</summary>
    public string AllowedVariablesCsv { get; private set; } = null!;

    public DateTimeOffset? PublishedAt { get; private set; }

    public Guid? PublishedBy { get; private set; }

    private WorkflowNotificationTemplateVersion()
    {
    }

    public static WorkflowNotificationTemplateVersion Create(
        Guid templateId,
        int versionNumber,
        string subject,
        string body,
        string allowedVariablesCsv)
    {
        if (templateId == Guid.Empty)
            throw new ArgumentException("Template id is required.", nameof(templateId));

        if (versionNumber < 1)
            throw new ArgumentException("Version number must be positive.", nameof(versionNumber));

        if (string.IsNullOrWhiteSpace(subject))
            throw new ArgumentException("Subject is required.", nameof(subject));

        if (string.IsNullOrWhiteSpace(body))
            throw new ArgumentException("Body is required.", nameof(body));

        return new WorkflowNotificationTemplateVersion
        {
            TemplateId = templateId,
            VersionNumber = versionNumber,
            Status = WorkflowTemplateStatus.Draft,
            Subject = subject.Trim(),
            Body = body.Trim(),
            AllowedVariablesCsv = allowedVariablesCsv?.Trim() ?? string.Empty,
        };
    }

    public IReadOnlyList<string> AllowedVariables =>
        AllowedVariablesCsv.Length == 0
            ? []
            : AllowedVariablesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public void UpdateContent(string subject, string body, string allowedVariablesCsv)
    {
        if (Status != WorkflowTemplateStatus.Draft)
            throw new InvalidOperationException("Only a draft template version can be edited; published versions are immutable.");

        if (string.IsNullOrWhiteSpace(subject))
            throw new ArgumentException("Subject is required.", nameof(subject));

        if (string.IsNullOrWhiteSpace(body))
            throw new ArgumentException("Body is required.", nameof(body));

        Subject = subject.Trim();
        Body = body.Trim();
        AllowedVariablesCsv = allowedVariablesCsv?.Trim() ?? string.Empty;
    }

    public void Publish(Guid publishedBy, DateTimeOffset publishedAt)
    {
        if (Status != WorkflowTemplateStatus.Draft)
            throw new InvalidOperationException("Only a draft template version can be published.");

        if (publishedBy == Guid.Empty)
            throw new ArgumentException("Publisher is required.", nameof(publishedBy));

        Status = WorkflowTemplateStatus.Published;
        PublishedAt = publishedAt;
        PublishedBy = publishedBy;
    }

    public void Deprecate()
    {
        if (Status != WorkflowTemplateStatus.Published)
            throw new InvalidOperationException("Only a published template version can be deprecated.");

        Status = WorkflowTemplateStatus.Deprecated;
    }
}
