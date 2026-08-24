using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One entry in the hospital's Privilege Catalog (spec §25) -- e.g. "Perform appendectomy". Credentialing and privileging are deliberately separate: holding a license does not itself authorize any procedure.</summary>
public sealed class ClinicalPrivilege : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public string? Specialty { get; private set; }

    public CredentialCategory? RequiredCredentialCategory { get; private set; }

    public bool IsActive { get; private set; }

    private ClinicalPrivilege()
    {
    }

    public static ClinicalPrivilege Create(string code, string name, string? description, string? specialty, CredentialCategory? requiredCredentialCategory)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Privilege code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Privilege name is required.", nameof(name));

        return new ClinicalPrivilege
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Specialty = string.IsNullOrWhiteSpace(specialty) ? null : specialty.Trim(),
            RequiredCredentialCategory = requiredCredentialCategory,
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
