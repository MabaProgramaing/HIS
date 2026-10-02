using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A GL accounting dimension for tagging which business unit a journal entry line belongs to
/// (spec §7) -- a broader grouping than Cost/Profit Center, typically used for segment reporting.
/// Not hierarchical.</summary>
public sealed class BusinessUnit : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private BusinessUnit()
    {
    }

    public static BusinessUnit Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Business unit code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Business unit name is required.", nameof(name));

        return new BusinessUnit
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
