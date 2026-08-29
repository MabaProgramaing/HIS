using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A tiered commission rate for a <see cref="Salesperson"/> (spec §19 Commission Rules) --
/// e.g. 5% up to $10,000 of revenue, 8% at $10,000 and above. Resolution mirrors
/// <see cref="PriceListLine"/>'s own tier logic exactly: the highest qualifying
/// <see cref="MinimumRevenue"/> threshold wins and its rate applies to the whole revenue figure
/// (not a marginal/graduated bracket calculation) -- the same "highest qualifying tier wins" rule
/// this codebase already established for quantity-based pricing tiers, reused here for
/// revenue-based commission tiers instead. A salesperson with no rules keeps using their own flat
/// <see cref="Salesperson.CommissionPercentage"/>, unchanged -- rules are additive and optional,
/// not a replacement for the simple case.</summary>
public sealed class CommissionRule : AuditableEntity
{
    public Guid SalespersonId { get; private set; }

    public decimal MinimumRevenue { get; private set; }

    public decimal CommissionPercentage { get; private set; }

    private CommissionRule()
    {
    }

    public static CommissionRule Create(Guid salespersonId, decimal minimumRevenue, decimal commissionPercentage)
    {
        if (salespersonId == Guid.Empty)
            throw new ArgumentException("Salesperson is required.", nameof(salespersonId));

        if (minimumRevenue < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumRevenue), "Minimum revenue cannot be negative.");

        if (commissionPercentage < 0 || commissionPercentage > 100)
            throw new ArgumentOutOfRangeException(nameof(commissionPercentage), "Commission percentage must be between 0 and 100.");

        return new CommissionRule
        {
            SalespersonId = salespersonId,
            MinimumRevenue = minimumRevenue,
            CommissionPercentage = commissionPercentage
        };
    }
}
