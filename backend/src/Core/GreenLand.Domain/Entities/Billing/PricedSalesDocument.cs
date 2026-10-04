using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// The header half of a priced sales document before it becomes an invoice -- a <see cref="Quotation"/> or a
/// <see cref="SalesOrder"/>: who it is for, what makes discounts apply (contract, a picked or manual
/// document-wide discount) and the totals the Discount Engine produced. Priced exactly as a
/// <see cref="SalesInvoice"/> is (<see cref="InvoicePricing"/>), so the figures a customer is quoted, the
/// order confirms and the invoice bills come from one calculation (spec §43, §173).
/// </summary>
public abstract class PricedSalesDocument : AuditableEntity
{
    public Guid CustomerId { get; private set; }

    /// <summary>The contract the sale is made under, which makes its contract discounts apply (spec §42).</summary>
    public Guid? ContractId { get; private set; }

    /// <summary>Who the sale is attributed to (spec §19); carried onto the invoice.</summary>
    public Guid? SalespersonId { get; private set; }

    public string? Description { get; private set; }

    /// <summary>The group company making the sale (spec §47); carried onto the invoice, which books it. Null in a
    /// single-company setup.</summary>
    public Guid? CompanyId { get; private set; }

    /// <summary>The currency the document is priced in (spec §44); null for the base currency. Invoices raised from it
    /// bill in the same currency.</summary>
    public string? CurrencyCode { get; private set; }

    /// <summary>Its rate to the base currency when it was priced: what credit exposure and sales controls value it at.</summary>
    public decimal ExchangeRate { get; private set; } = 1m;

    /// <summary>A discount picked for the whole document -- or <see cref="HeaderDiscountType"/> for a manual
    /// one, never both.</summary>
    public Guid? DiscountRuleSetId { get; private set; }

    public InvoiceDiscountType? HeaderDiscountType { get; private set; }

    public decimal HeaderDiscountValue { get; private set; }

    public decimal Subtotal { get; private set; }

    public decimal DiscountTotal { get; private set; }

    public decimal TaxTotal { get; private set; }

    /// <summary><see cref="Subtotal"/> - <see cref="DiscountTotal"/> + <see cref="TaxTotal"/>.</summary>
    public decimal Total { get; private set; }

    public decimal NetTotal => Subtotal - DiscountTotal;

    /// <summary>The date discounts and tax rates are matched against.</summary>
    public abstract DateOnly PricingDate { get; }

    public void SetCurrency(string? currencyCode, decimal exchangeRate)
    {
        if (exchangeRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(exchangeRate), "An exchange rate must be greater than zero.");

        CurrencyCode = string.IsNullOrWhiteSpace(currencyCode) ? null : currencyCode.Trim().ToUpperInvariant();
        ExchangeRate = CurrencyCode is null ? 1m : exchangeRate;
    }

    public void AssignCompany(Guid? companyId)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        CompanyId = companyId;
    }

    protected void SetParty(Guid customerId, Guid? contractId, Guid? salespersonId, string? description)
    {
        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (contractId == Guid.Empty)
            throw new ArgumentException("Contract cannot be an empty id.", nameof(contractId));

        if (salespersonId == Guid.Empty)
            throw new ArgumentException("Salesperson cannot be an empty id.", nameof(salespersonId));

        CustomerId = customerId;
        ContractId = contractId;
        SalespersonId = salespersonId;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    /// <summary>The customer's group is not part of the document, so the caller supplies it.</summary>
    public DiscountParty DiscountPartyFor(Guid? customerGroupId) =>
        new(DiscountDirection.Sales, PricingDate, CustomerId, customerGroupId, ContractId: ContractId);

    /// <summary>Prices every line at once -- a document-level discount is shared across the lines, so no
    /// line's amounts are final until all are known -- and records the header's discount choice.</summary>
    protected IReadOnlyList<InvoiceLinePricing> PriceLines(IReadOnlyList<InvoiceLineDraft> lines, InvoiceDiscountTerms discounts)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(discounts);

        var pricing = InvoicePricing.Calculate(lines, DiscountPartyFor(discounts.CustomerGroupId), discounts);

        DiscountRuleSetId = discounts.DiscountRuleSet?.Id;
        HeaderDiscountType = discounts.DiscountType;
        HeaderDiscountValue = discounts.DiscountValue;

        return pricing;
    }

    protected void SetTotals(IEnumerable<PricedSalesLine> lines)
    {
        var all = lines.ToList();
        Subtotal = all.Sum(l => l.GrossAmount);
        DiscountTotal = all.Sum(l => l.DiscountAmount);
        TaxTotal = all.Sum(l => l.TaxAmount);
        Total = Subtotal - DiscountTotal + TaxTotal;
    }
}
