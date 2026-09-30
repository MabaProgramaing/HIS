namespace GreenLand.Domain.Entities.Billing;

/// <summary>One <see cref="TaxCode"/>'s rate as it applies to an invoice line, in application order.</summary>
public sealed record TaxRateComponent(Guid TaxCodeId, decimal Rate, bool IsCompound);

public sealed record TaxComponentAmount(Guid TaxCodeId, decimal Rate, decimal TaxableAmount, decimal TaxAmount);

/// <summary>
/// The tax an invoice line was charged under: either a single <see cref="TaxCode"/> or a
/// <see cref="TaxGroup"/>, resolved to its rates by the application layer (the aggregate cannot
/// load them itself). Each component is rounded exactly as <see cref="TaxTransaction.Create"/>
/// rounds, so the per-line tax and the tax transactions recorded for it at posting always agree to
/// the last digit.
/// </summary>
public sealed record InvoiceLineTax
{
    public Guid? TaxCodeId { get; }

    public Guid? TaxGroupId { get; }

    public IReadOnlyList<TaxRateComponent> Components { get; }

    private InvoiceLineTax(Guid? taxCodeId, Guid? taxGroupId, IReadOnlyList<TaxRateComponent> components)
    {
        if (components.Count == 0)
            throw new ArgumentException("A tax must have at least one rate.", nameof(components));

        if (components.Any(c => c.Rate < 0))
            throw new ArgumentOutOfRangeException(nameof(components), "Tax rates cannot be negative.");

        TaxCodeId = taxCodeId;
        TaxGroupId = taxGroupId;
        Components = components;
    }

    public static InvoiceLineTax ForCode(Guid taxCodeId, decimal rate)
    {
        if (taxCodeId == Guid.Empty)
            throw new ArgumentException("Tax code is required.", nameof(taxCodeId));

        return new InvoiceLineTax(taxCodeId, null, [new TaxRateComponent(taxCodeId, rate, IsCompound: false)]);
    }

    public static InvoiceLineTax ForGroup(Guid taxGroupId, IReadOnlyList<TaxRateComponent> components)
    {
        if (taxGroupId == Guid.Empty)
            throw new ArgumentException("Tax group is required.", nameof(taxGroupId));

        return new InvoiceLineTax(null, taxGroupId, components);
    }

    /// <summary>A compound component is taxed on the base plus every earlier component's tax (spec §39). Each
    /// component is rounded by the tax rounding rule (spec §94).</summary>
    public IReadOnlyList<TaxComponentAmount> Apply(decimal taxableAmount, RoundingRule? rounding = null)
    {
        var rule = rounding ?? RoundingRules.Default.Tax;
        var amounts = new List<TaxComponentAmount>(Components.Count);
        var runningTax = 0m;

        foreach (var component in Components)
        {
            var componentBase = component.IsCompound ? taxableAmount + runningTax : taxableAmount;
            var tax = rule.Round(componentBase * component.Rate / 100m);
            amounts.Add(new TaxComponentAmount(component.TaxCodeId, component.Rate, componentBase, tax));
            runningTax += tax;
        }

        return amounts;
    }
}
