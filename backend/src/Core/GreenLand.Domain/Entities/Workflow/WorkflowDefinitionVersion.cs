using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// One version of a workflow definition's executable step graph (JSON). Published versions are
/// immutable — editing a published workflow creates a new draft version, and in-flight instances
/// keep executing the exact version they started on (spec §10, SWF-VER-001/002).
/// </summary>
public sealed class WorkflowDefinitionVersion : AuditableEntity
{
    public Guid WorkflowDefinitionId { get; private set; }

    public int VersionNumber { get; private set; }

    public WorkflowDefinitionVersionStatus Status { get; private set; }

    /// <summary>The step graph as JSON. Parsed and validated by the application-layer graph model, never interpreted here.</summary>
    public string StepsJson { get; private set; } = null!;

    public string? ChangeReason { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public Guid? PublishedBy { get; private set; }

    private WorkflowDefinitionVersion()
    {
    }

    public static WorkflowDefinitionVersion Create(
        Guid workflowDefinitionId,
        int versionNumber,
        string stepsJson,
        string? changeReason)
    {
        if (workflowDefinitionId == Guid.Empty)
            throw new ArgumentException("Workflow definition id is required.", nameof(workflowDefinitionId));

        if (versionNumber < 1)
            throw new ArgumentException("Version number must be positive.", nameof(versionNumber));

        if (string.IsNullOrWhiteSpace(stepsJson))
            throw new ArgumentException("Steps JSON is required.", nameof(stepsJson));

        return new WorkflowDefinitionVersion
        {
            WorkflowDefinitionId = workflowDefinitionId,
            VersionNumber = versionNumber,
            Status = WorkflowDefinitionVersionStatus.Draft,
            StepsJson = stepsJson,
            ChangeReason = string.IsNullOrWhiteSpace(changeReason) ? null : changeReason.Trim(),
        };
    }

    public void UpdateSteps(string stepsJson, string? changeReason)
    {
        if (Status is not (WorkflowDefinitionVersionStatus.Draft or WorkflowDefinitionVersionStatus.Invalid))
            throw new InvalidOperationException("Only a draft version can be edited; published versions are immutable.");

        if (string.IsNullOrWhiteSpace(stepsJson))
            throw new ArgumentException("Steps JSON is required.", nameof(stepsJson));

        StepsJson = stepsJson;
        ChangeReason = string.IsNullOrWhiteSpace(changeReason) ? null : changeReason.Trim();
        Status = WorkflowDefinitionVersionStatus.Draft;
    }

    public void MarkInvalid()
    {
        if (Status is not (WorkflowDefinitionVersionStatus.Draft or WorkflowDefinitionVersionStatus.Invalid))
            throw new InvalidOperationException("Only a draft version can be marked invalid.");

        Status = WorkflowDefinitionVersionStatus.Invalid;
    }

    public void Publish(Guid publishedBy, DateTimeOffset publishedAt)
    {
        if (Status != WorkflowDefinitionVersionStatus.Draft)
            throw new InvalidOperationException("Only a validated draft version can be published.");

        if (publishedBy == Guid.Empty)
            throw new ArgumentException("Publisher is required.", nameof(publishedBy));

        Status = WorkflowDefinitionVersionStatus.Published;
        PublishedAt = publishedAt;
        PublishedBy = publishedBy;
    }

    public void Deprecate()
    {
        if (Status != WorkflowDefinitionVersionStatus.Published)
            throw new InvalidOperationException("Only a published version can be deprecated.");

        Status = WorkflowDefinitionVersionStatus.Deprecated;
    }
}
