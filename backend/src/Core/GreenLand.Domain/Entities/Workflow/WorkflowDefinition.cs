using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A named, module-agnostic process (e.g. "hr-leave-approval") owned by the shared workflow
/// platform. Executable behavior lives in immutable published <see cref="WorkflowDefinitionVersion"/>
/// rows; the definition itself only carries stable identity and scope (spec §9, SWF-GOV-003).
/// </summary>
public sealed class WorkflowDefinition : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    /// <summary>Owning source module code (e.g. "hr", "inventory"). The platform stays generic; this only scopes and labels.</summary>
    public string SourceModule { get; private set; } = null!;

    /// <summary>Business entity type the workflow orchestrates (e.g. "LeaveRequest").</summary>
    public string EntityType { get; private set; } = null!;

    public bool IsArchived { get; private set; }

    private WorkflowDefinition()
    {
    }

    public static WorkflowDefinition Create(
        string code,
        string name,
        string sourceModule,
        string entityType,
        string? description)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(sourceModule))
            throw new ArgumentException("Source module is required.", nameof(sourceModule));

        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("Entity type is required.", nameof(entityType));

        return new WorkflowDefinition
        {
            Code = code.Trim().ToLowerInvariant(),
            Name = name.Trim(),
            SourceModule = sourceModule.Trim().ToLowerInvariant(),
            EntityType = entityType.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
        };
    }

    public void UpdateDetails(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void Archive() => IsArchived = true;

    public void Unarchive() => IsArchived = false;
}
