using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// One additional charge on a <see cref="LandedCostAllocation"/> -- a freight bill, a customs assessment,
/// an insurance premium (spec §132) -- with how it is classified (<see cref="Treatment"/>), who bills it
/// (<see cref="Payee"/>), its tax, and for an inventory-cost charge the basis it is shared across the
/// received lines on. Each charge carries its own basis because real charges differ: freight follows
/// weight while duty follows value, on the same shipment.
///
/// <b>Tax.</b> A recoverable tax is not a cost of the goods -- it is reclaimed -- and is recognised as input
/// tax by the invoice that bills the charge, so it is recorded here for reference only. A tax that cannot
/// be reclaimed is part of what the charge costs, and is capitalised or expensed with it
/// (<see cref="CostAmount"/>). The invoice clearing such a charge's accrual therefore carries the tax in
/// its line amount rather than as input tax.
/// </summary>
public sealed class LandedCostCharge : AuditableEntity
{
    public Guid LandedCostAllocationId { get; private set; }

    public int LineNumber { get; private set; }

    public LandedCostChargeType ChargeType { get; private set; }

    public LandedCostTreatment Treatment { get; private set; }

    /// <summary>Only meaningful for <see cref="LandedCostTreatment.InventoryCost"/>; an expense charge is not allocated.</summary>
    public LandedCostAllocationBasis AllocationBasis { get; private set; }

    public LandedCostPayee Payee { get; private set; }

    /// <summary>The AP supplier that bills the charge. Required for a third party so the accrual can be traced
    /// to whoever will invoice it; optional for the goods supplier, who is already known from the order.</summary>
    public Guid? SupplierId { get; private set; }

    /// <summary>The number on the freight bill, customs declaration or policy, as printed.</summary>
    public string? Reference { get; private set; }

    /// <summary>The charge before tax, in the base currency -- what the allocation spreads and what posts to the ledger.</summary>
    public decimal Amount { get; private set; }

    /// <summary>The currency the charge was billed in (spec §44). Null only on charges from before multi-currency, which
    /// are in the base currency; a charge with no currency of its own is base-currency too.</summary>
    public string? CurrencyCode { get; private set; }

    /// <summary>The charge before tax in <see cref="CurrencyCode"/>, as billed. Equal to <see cref="Amount"/> for a base-currency charge.</summary>
    public decimal DocumentAmount { get; private set; }

    /// <summary>Base-currency units per unit of <see cref="CurrencyCode"/>, fixed when the charge was recorded.</summary>
    public decimal ExchangeRate { get; private set; } = 1m;

    public DateOnly? ExchangeRateDate { get; private set; }

    /// <summary>Where <see cref="ExchangeRate"/> came from; null for a base-currency charge, where nothing was looked up.</summary>
    public ExchangeRateSource? ExchangeRateSource { get; private set; }

    public Guid? TaxCodeId { get; private set; }

    /// <summary>The tax code's rate when the charge was recorded, so a later rate change cannot alter it.</summary>
    public decimal TaxRate { get; private set; }

    public decimal TaxAmount { get; private set; }

    public bool IsTaxRecoverable { get; private set; }

    /// <summary>For an expense charge, the account it lands in when not the posting rule's default.</summary>
    public Guid? ExpenseAccountId { get; private set; }

    /// <summary>The third party's purchase invoice that billed this charge and clears its accrual; null until linked.</summary>
    public Guid? PurchaseInvoiceId { get; private set; }

    public bool IsTaxable => TaxCodeId is not null;

    /// <summary>What the charge actually costs the business: the amount, plus any tax that cannot be reclaimed.</summary>
    public decimal CostAmount => Amount + (IsTaxRecoverable ? 0m : TaxAmount);

    private LandedCostCharge()
    {
    }

    internal void LinkInvoice(Guid purchaseInvoiceId)
    {
        if (purchaseInvoiceId == Guid.Empty)
            throw new ArgumentException("Purchase invoice is required.", nameof(purchaseInvoiceId));

        PurchaseInvoiceId = purchaseInvoiceId;
    }

    internal void UnlinkInvoice() => PurchaseInvoiceId = null;

    /// <param name="amount">The charge before tax, in the base currency.</param>
    /// <param name="currency">The currency and rate the charge was billed at; null for a base-currency charge.</param>
    /// <param name="documentAmount">The charge before tax in <paramref name="currency"/>; defaults to <paramref name="amount"/>
    /// when the charge is in the base currency.</param>
    internal static LandedCostCharge Create(
        Guid allocationId,
        int lineNumber,
        LandedCostChargeType chargeType,
        LandedCostTreatment treatment,
        LandedCostAllocationBasis allocationBasis,
        LandedCostPayee payee,
        decimal amount,
        Guid? supplierId = null,
        string? reference = null,
        Guid? taxCodeId = null,
        decimal taxRate = 0m,
        bool isTaxRecoverable = true,
        Guid? expenseAccountId = null,
        DocumentCurrency? currency = null,
        decimal? documentAmount = null,
        RoundingRule? taxRounding = null)
    {
        if (!Enum.IsDefined(chargeType) || !Enum.IsDefined(treatment) || !Enum.IsDefined(allocationBasis) || !Enum.IsDefined(payee))
            throw new ArgumentException("Charge type, treatment, allocation basis and payee must be recognized values.", nameof(chargeType));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "A charge amount must be greater than zero.");

        if (documentAmount is { } docAmount && docAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(documentAmount), "A charge amount must be greater than zero.");

        if (currency is { Rate: <= 0 })
            throw new ArgumentOutOfRangeException(nameof(currency), "An exchange rate must be greater than zero.");

        if (new[] { supplierId, taxCodeId, expenseAccountId }.Contains(Guid.Empty))
            throw new ArgumentException("A referenced supplier, tax code or account cannot be an empty id.", nameof(supplierId));

        if (payee == LandedCostPayee.ThirdParty && supplierId is null)
            throw new ArgumentException("A charge billed by a third party must name that supplier.", nameof(supplierId));

        if (taxRate < 0)
            throw new ArgumentOutOfRangeException(nameof(taxRate), "A tax rate cannot be negative.");

        if (taxCodeId is null && taxRate != 0)
            throw new ArgumentException("A tax rate needs the tax code it came from.", nameof(taxRate));

        if (treatment == LandedCostTreatment.InventoryCost && expenseAccountId is not null)
            throw new ArgumentException("An inventory-cost charge is capitalised into stock, so it takes no expense account.", nameof(expenseAccountId));

        return new LandedCostCharge
        {
            LandedCostAllocationId = allocationId,
            LineNumber = lineNumber,
            ChargeType = chargeType,
            Treatment = treatment,
            AllocationBasis = allocationBasis,
            Payee = payee,
            SupplierId = supplierId,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Amount = amount,
            CurrencyCode = currency?.Code,
            DocumentAmount = documentAmount ?? amount,
            ExchangeRate = currency?.Rate ?? 1m,
            ExchangeRateDate = currency?.RateDate,
            ExchangeRateSource = currency?.Source,
            TaxCodeId = taxCodeId,
            TaxRate = taxRate,
            TaxAmount = taxRounding is null ? Math.Round(amount * taxRate / 100m, 4) : taxRounding.Round(amount * taxRate / 100m),
            IsTaxRecoverable = taxCodeId is null || isTaxRecoverable,
            ExpenseAccountId = expenseAccountId,
        };
    }
}
