using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// Catalog row for a business entity type a workflow can orchestrate (spec §9 "supported entity
/// types"). Definitions pick from this catalog instead of free-typing module/entity strings, so
/// the platform's scope stays curated and the authoring UI can offer autocomplete.
/// </summary>
public sealed class WorkflowEntityType : AuditableEntity
{
    public string SourceModule { get; private set; } = null!;

    /// <summary>Stable technical code, e.g. "LeaveRequest".</summary>
    public string Code { get; private set; } = null!;

    public string DisplayName { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private WorkflowEntityType()
    {
    }

    public static WorkflowEntityType Create(string sourceModule, string code, string displayName)
    {
        if (string.IsNullOrWhiteSpace(sourceModule))
            throw new ArgumentException("Source module is required.", nameof(sourceModule));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name is required.", nameof(displayName));

        return new WorkflowEntityType
        {
            SourceModule = sourceModule.Trim().ToLowerInvariant(),
            Code = code.Trim(),
            DisplayName = displayName.Trim(),
            IsActive = true,
        };
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
