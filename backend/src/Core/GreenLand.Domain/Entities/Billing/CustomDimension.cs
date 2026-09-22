using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>The spec's own catch-all "Custom Dimension" (spec §7) -- a single admin-managed dimension
/// slot for whatever an implementation needs to tag journal entry lines by that isn't one of the other
/// nine named dimensions, without requiring a schema change. Not hierarchical.</summary>
public sealed class CustomDimension : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private CustomDimension()
    {
    }

    public static CustomDimension Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Custom dimension code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Custom dimension name is required.", nameof(name));

        return new CustomDimension
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
