using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A GL accounting dimension for tagging which geographic region a journal entry line belongs
/// to (spec §7). Not hierarchical.</summary>
public sealed class Region : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private Region()
    {
    }

    public static Region Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Region code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Region name is required.", nameof(name));

        return new Region
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
