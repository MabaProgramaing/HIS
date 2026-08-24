using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One entry in the Competency Framework catalog (spec §30) -- e.g. "Ventilator management". Lean lookup, matching the existing JobFamily/JobGrade precedent (Create + SetActive + List only).</summary>
public sealed class Competency : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public CompetencyType Type { get; private set; }

    public bool IsActive { get; private set; }

    private Competency()
    {
    }

    public static Competency Create(string code, string name, string? description, CompetencyType type)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Competency code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Competency name is required.", nameof(name));

        return new Competency
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Type = type,
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
