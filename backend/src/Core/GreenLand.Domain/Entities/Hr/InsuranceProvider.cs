using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An external insurance carrier (spec §62) -- a lean catalog, matching <see cref="ClinicalPrivilege"/>.</summary>
public sealed class InsuranceProvider : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ContactInfo { get; private set; }

    public bool IsActive { get; private set; }

    private InsuranceProvider()
    {
    }

    public static InsuranceProvider Create(string code, string name, string? contactInfo)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Provider code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Provider name is required.", nameof(name));

        return new InsuranceProvider
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ContactInfo = string.IsNullOrWhiteSpace(contactInfo) ? null : contactInfo.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, string? contactInfo)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Provider name is required.", nameof(name));

        Name = name.Trim();
        ContactInfo = string.IsNullOrWhiteSpace(contactInfo) ? null : contactInfo.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
