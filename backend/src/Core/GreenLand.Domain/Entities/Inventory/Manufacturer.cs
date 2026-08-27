using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A manufacturer / brand reference for items and stock lots (spec §7.1, §35). Minimal master
/// record — the commercial relationship lives on <see cref="Supplier"/>, not here.
/// </summary>
public sealed class Manufacturer : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public string? Country { get; private set; }

    public bool IsActive { get; private set; }

    private Manufacturer()
    {
    }

    public static Manufacturer Create(string code, string name, string? arabicName = null, string? country = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Manufacturer code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Manufacturer name is required.", nameof(name));

        return new Manufacturer
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim(),
            IsActive = true,
        };
    }

    public void Update(string name, string? arabicName, string? country)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Manufacturer name is required.", nameof(name));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
