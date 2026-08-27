using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An ISO 4217 currency the system can transact/report in (spec §44-46). Exactly one active
/// row should have <see cref="IsBaseCurrency"/> set -- enforced by the application layer (a domain
/// invariant across the whole table isn't expressible on a single aggregate).</summary>
public sealed class Currency : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string Symbol { get; private set; } = null!;

    public int DecimalPlaces { get; private set; }

    public bool IsBaseCurrency { get; private set; }

    public bool IsActive { get; private set; } = true;

    private Currency()
    {
    }

    public static Currency Create(string code, string name, string symbol, int decimalPlaces, bool isBaseCurrency)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length != 3)
            throw new ArgumentException("Currency code must be a 3-letter ISO 4217 code.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Currency name is required.", nameof(name));

        if (decimalPlaces < 0)
            throw new ArgumentOutOfRangeException(nameof(decimalPlaces), "Decimal places cannot be negative.");

        return new Currency
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Symbol = symbol.Trim(),
            DecimalPlaces = decimalPlaces,
            IsBaseCurrency = isBaseCurrency
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
