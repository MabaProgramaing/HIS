using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A GL accounting dimension for tagging which legal entity a journal entry line belongs to
/// (spec §7). This is a labeling dimension only -- it does not itself implement Multi-Company/
/// Consolidation (spec §47-50, a separate, much larger architectural concern involving inter-company
/// eliminations and consolidated reporting, not started). The spec doesn't describe companies as
/// hierarchical here, so this has no parent reference (unlike <see cref="CostCenter"/>).</summary>
public sealed class Company : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private Company()
    {
    }

    public static Company Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Company code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Company name is required.", nameof(name));

        return new Company
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
