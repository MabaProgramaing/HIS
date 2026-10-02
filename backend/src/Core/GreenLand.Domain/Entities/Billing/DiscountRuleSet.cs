using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// A named discount program (spec §42) -- "Ramadan 2026 Promotion", "Wholesale Customers", "Acme
/// Contract Terms" -- bundling ordered <see cref="DiscountRule"/>s the way a <see cref="TaxGroup"/>
/// bundles its members. The set says who and when (direction, party, contract, effective dates, whether
/// it applies automatically or only when picked); each rule says how much, at which
/// <see cref="DiscountStage"/>, for which items and from which breakpoint.
///
/// Rules are append-only and never edited, and the set itself is only ever deactivated: a draft invoice
/// was priced under the rules as they stood, and posting re-prices it and refuses if the result changed
/// (see <c>InvoicePricingResolver</c>), so revising a discount means retiring the set and creating a new
/// one rather than rewriting history under drafts that still reference it.
/// </summary>
public sealed class DiscountRuleSet : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public DiscountKind Kind { get; private set; }

    public DiscountDirection Direction { get; private set; }

    public DiscountApplication Application { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public Guid? CustomerId { get; private set; }

    public Guid? CustomerGroupId { get; private set; }

    public Guid? SupplierId { get; private set; }

    /// <summary>Limits the set to invoices raised under this <see cref="Contract"/> (spec §42 Contract Discount).</summary>
    public Guid? ContractId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private readonly List<DiscountRule> _rules = [];

    public IReadOnlyCollection<DiscountRule> Rules => _rules.AsReadOnly();

    /// <summary>How narrowly the set targets its party, for precedence between rules that both match (see
    /// <see cref="InvoicePricing"/>). A contract is narrower than the customer it is with, who is narrower
    /// than their group. Weighted below any item scope a rule carries (<see cref="DiscountRule.Specificity"/>).</summary>
    public int Specificity =>
        (ContractId is null ? 0 : 8) + (CustomerId is null && SupplierId is null ? 0 : 4) + (CustomerGroupId is null ? 0 : 2);

    private DiscountRuleSet()
    {
    }

    public static DiscountRuleSet Create(
        string code,
        string nameEn,
        string? nameAr,
        DiscountKind kind,
        DiscountDirection direction,
        DiscountApplication application,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo = null,
        Guid? customerId = null,
        Guid? customerGroupId = null,
        Guid? supplierId = null,
        Guid? contractId = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Discount code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Discount English name is required.", nameof(nameEn));

        if (!Enum.IsDefined(kind) || !Enum.IsDefined(direction) || !Enum.IsDefined(application))
            throw new ArgumentException("Discount kind, direction and application must be recognized values.", nameof(kind));

        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before the effective-from date.", nameof(effectiveTo));

        if (new[] { customerId, customerGroupId, supplierId, contractId }.Contains(Guid.Empty))
            throw new ArgumentException("A scoping party cannot be an empty id.", nameof(customerId));

        if (direction == DiscountDirection.Purchase && (customerId is not null || customerGroupId is not null))
            throw new ArgumentException("A purchase discount is scoped to a supplier, not a customer or customer group.", nameof(customerId));

        if (direction == DiscountDirection.Sales && supplierId is not null)
            throw new ArgumentException("A sales discount is scoped to a customer or customer group, not a supplier.", nameof(supplierId));

        if (customerId is not null && customerGroupId is not null)
            throw new ArgumentException("A discount is scoped to a customer or to a customer group, not both.", nameof(customerGroupId));

        var kindError = kind switch
        {
            DiscountKind.Customer when customerId is null => "A customer discount must name its customer.",
            DiscountKind.CustomerGroup when customerGroupId is null => "A customer group discount must name its customer group.",
            DiscountKind.Supplier when supplierId is null => "A supplier discount must name its supplier.",
            DiscountKind.Contract when contractId is null => "A contract discount must name its contract.",
            DiscountKind.Wholesale when direction != DiscountDirection.Sales => "A wholesale discount is given on sales.",
            DiscountKind.Seasonal or DiscountKind.Promotion when effectiveTo is null => $"A {kind.ToString().ToLowerInvariant()} discount must end on a date.",
            DiscountKind.Coupon when application != DiscountApplication.OnRequest => "A coupon only applies when it is presented, so it cannot be automatic.",
            _ => null,
        };

        if (kindError is not null)
            throw new ArgumentException(kindError, nameof(kind));

        return new DiscountRuleSet
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim(),
            Kind = kind,
            Direction = direction,
            Application = application,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            CustomerId = customerId,
            CustomerGroupId = customerGroupId,
            SupplierId = supplierId,
            ContractId = contractId,
        };
    }

    /// <summary>Appends a rule after the existing ones. Order only settles a tie precedence cannot
    /// otherwise break, but it is kept stable so the same invoice always prices the same way.</summary>
    public DiscountRule AddRule(
        DiscountStage stage,
        InvoiceDiscountType valueType,
        decimal value,
        Guid? itemId = null,
        Guid? itemCategoryId = null,
        decimal minimumQuantity = 0m,
        decimal minimumAmount = 0m)
    {
        if (!IsActive)
            throw new InvalidOperationException("Cannot add a rule to a deactivated discount.");

        var kindError = Kind switch
        {
            DiscountKind.Item when itemId is null && itemCategoryId is null => "An item discount's rules must name an item or item category.",
            DiscountKind.Quantity when stage == DiscountStage.Invoice || minimumQuantity <= 0 => "A quantity discount's rules are line or item rules with a minimum quantity.",
            DiscountKind.Volume when stage != DiscountStage.Invoice || minimumAmount <= 0 => "A volume discount's rules are invoice rules with a minimum invoice amount.",
            _ => null,
        };

        if (kindError is not null)
            throw new ArgumentException(kindError, nameof(stage));

        var rule = DiscountRule.Create(_rules.Count, stage, valueType, value, itemId, itemCategoryId, minimumQuantity, minimumAmount);
        rule.AssignToRuleSet(Id);
        _rules.Add(rule);
        return rule;
    }

    public bool IsEffectiveOn(DateOnly date) => date >= EffectiveFrom && (EffectiveTo is null || date <= EffectiveTo);

    /// <summary>Whether the set can discount an invoice for this party on this date at all -- before any
    /// of its rules is checked against the lines.</summary>
    public bool AppliesTo(DiscountParty party) =>
        IsActive
        && Direction == party.Direction
        && IsEffectiveOn(party.Date)
        && (CustomerId is null || CustomerId == party.CustomerId)
        && (CustomerGroupId is null || CustomerGroupId == party.CustomerGroupId)
        && (SupplierId is null || SupplierId == party.SupplierId)
        && (ContractId is null || ContractId == party.ContractId);

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
