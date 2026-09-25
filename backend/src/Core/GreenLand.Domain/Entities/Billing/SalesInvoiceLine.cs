namespace GreenLand.Domain.Entities.Billing;

/// <summary>One charged line of a <see cref="SalesInvoice"/> (spec §16), in the priced shape every sales
/// document shares (<see cref="PricedSalesLine"/>), plus the revenue account it posts to.
/// <see cref="SalesOrderLineId"/> names the order line it bills when the invoice was raised from a Sales
/// Order or its Delivery Note (spec §16 "Invoice from Delivery" / "Direct Invoice").</summary>
public sealed class SalesInvoiceLine : PricedSalesLine
{
    public Guid SalesInvoiceId { get; private set; }

    public Guid RevenueAccountId { get; private set; }

    public Guid? SalesOrderLineId { get; private set; }

    private SalesInvoiceLine()
    {
    }

    internal static SalesInvoiceLine Create(int lineNumber, InvoiceLineDraft draft, Guid revenueAccountId, InvoiceLinePricing pricing)
    {
        if (revenueAccountId == Guid.Empty)
            throw new ArgumentException("Revenue account is required.", nameof(revenueAccountId));

        var line = new SalesInvoiceLine { RevenueAccountId = revenueAccountId, SalesOrderLineId = draft.SourceLineId };
        line.Price(lineNumber, draft, pricing);
        return line;
    }

    internal void AssignToInvoice(Guid salesInvoiceId) => SalesInvoiceId = salesInvoiceId;
}
