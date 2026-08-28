using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A named price list (spec §18) -- e.g. Retail, Wholesale, VIP, Distributor -- holding one
/// currency's worth of per-item pricing tiers (<see cref="Lines"/>). Deliberately one currency per
/// list rather than a currency-per-line (spec §17's "Currency Pricing"): a distinct price list per
/// currency (e.g. "Wholesale -- USD" vs "Wholesale -- EUR") is simpler to reason about and matches
/// how the example lists in the spec are already named by audience, not currency.</summary>
public sealed class PriceList : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public Guid CurrencyId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private readonly List<PriceListLine> _lines = [];

    public IReadOnlyCollection<PriceListLine> Lines => _lines.AsReadOnly();

    private PriceList()
    {
    }

    public static PriceList Create(string code, string name, Guid currencyId)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Price list code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Price list name is required.", nameof(name));

        if (currencyId == Guid.Empty)
            throw new ArgumentException("Currency is required.", nameof(currencyId));

        return new PriceList
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            CurrencyId = currencyId
        };
    }

    public PriceListLine AddLine(Guid itemId, decimal price, decimal minimumQuantity, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (!IsActive)
            throw new InvalidOperationException("Cannot add a line to a deactivated price list.");

        var line = PriceListLine.Create(itemId, price, minimumQuantity, effectiveFrom, effectiveTo);
        line.AssignToPriceList(Id);
        _lines.Add(line);
        return line;
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
