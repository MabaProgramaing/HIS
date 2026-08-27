using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A named tax rate, effective over a date range (spec §39 Tax Codes, §40's "Tax Date"
/// configurability) -- e.g. "Standard VAT 15%", "Zero-Rated 0%". A zero <see cref="Rate"/> models
/// spec §39's Zero Rated case directly; a transaction with no tax code at all models Tax Exempt.
/// Deliberately no per-Country/Company/Branch/Customer/Supplier/Item configurability (spec §40's
/// other listed scopes) -- most of those dimensions/entities don't exist anywhere in this codebase
/// yet, and Customer/Supplier/Item all belong to modules this session has been keeping change out
/// of (see this slice's own "not part of this slice" notes).</summary>
public sealed class TaxCode : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public decimal Rate { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public bool IsActive { get; private set; } = true;

    private TaxCode()
    {
    }

    public static TaxCode Create(string code, string name, decimal rate, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Tax code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Tax code name is required.", nameof(name));

        if (rate < 0)
            throw new ArgumentOutOfRangeException(nameof(rate), "Tax rate cannot be negative.");

        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before the effective-from date.", nameof(effectiveTo));

        return new TaxCode
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Rate = rate,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo
        };
    }

    public bool IsEffectiveOn(DateOnly date) => date >= EffectiveFrom && (EffectiveTo is null || date <= EffectiveTo);

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
