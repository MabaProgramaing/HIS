using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A GL accounting dimension for tagging which physical/organizational branch a journal entry
/// line belongs to (spec §7). Deliberately separate from any Facility concept elsewhere in the system
/// (this codebase keeps each module's domain entities independent -- see <see cref="CostCenter"/>'s own
/// note); a GL dimension needs to be usable by any module's journal entries. Not hierarchical.</summary>
public sealed class Branch : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private Branch()
    {
    }

    public static Branch Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Branch code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Branch name is required.", nameof(name));

        return new Branch
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
