using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// Spec §43's calculation order as configuration: which <see cref="DiscountStage"/> applies first,
/// second and third, and whether tax is charged on the discounted or the undiscounted amount. Mirrors
/// <see cref="PostingRule"/>'s shape -- an admin sets it once per kind of document, pricing reads it, and
/// nothing is hardcoded in a handler. With no row configured, <see cref="DiscountCalculationOrder.Default"/>
/// (spec §43's own example) applies.
///
/// Keyed by <see cref="Direction"/> rather than by jurisdiction because this system has one tax regime
/// per company and no jurisdiction entity to hang it on; sales and purchases are where the legislation
/// actually differs in practice (e.g. supplier settlement discounts that do not reduce input tax).
/// </summary>
public sealed class DiscountCalculationPolicy : AuditableEntity
{
    public DiscountDirection Direction { get; private set; }

    public DiscountStage FirstStage { get; private set; }

    public DiscountStage SecondStage { get; private set; }

    public DiscountStage ThirdStage { get; private set; }

    public DiscountTaxBase TaxBase { get; private set; }

    private DiscountCalculationPolicy()
    {
    }

    public static DiscountCalculationPolicy Create(
        DiscountDirection direction, DiscountStage firstStage, DiscountStage secondStage, DiscountStage thirdStage, DiscountTaxBase taxBase)
    {
        if (!Enum.IsDefined(direction))
            throw new ArgumentException("Direction must be a recognized value.", nameof(direction));

        var policy = new DiscountCalculationPolicy { Direction = direction };
        policy.Configure(firstStage, secondStage, thirdStage, taxBase);
        return policy;
    }

    /// <summary>Edited in place, one row per direction for the life of the system, as a
    /// <see cref="PostingRule"/> is -- drafts priced under the old order are caught at posting.</summary>
    public void Configure(DiscountStage firstStage, DiscountStage secondStage, DiscountStage thirdStage, DiscountTaxBase taxBase)
    {
        // Validates the permutation and the tax base before anything is changed.
        _ = new DiscountCalculationOrder([firstStage, secondStage, thirdStage], taxBase);

        FirstStage = firstStage;
        SecondStage = secondStage;
        ThirdStage = thirdStage;
        TaxBase = taxBase;
    }

    public DiscountCalculationOrder ToOrder() => new([FirstStage, SecondStage, ThirdStage], TaxBase);
}
