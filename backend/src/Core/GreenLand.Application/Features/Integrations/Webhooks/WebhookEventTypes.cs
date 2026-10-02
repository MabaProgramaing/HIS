namespace GreenLand.Application.Features.Integrations.Webhooks;

/// <summary>
/// The Billing events an external system can subscribe to (spec §98). Each names the scope an application must
/// hold to be told about it: a webhook must not be a side door around the scopes that limit the API, so an
/// application only hears about data it could have fetched itself.
/// </summary>
public static class WebhookEventTypes
{
    public const string SalesInvoicePosted = "billing.sales-invoice.posted";
    public const string SalesInvoicePaid = "billing.sales-invoice.paid";
    public const string CustomerPaymentReceived = "billing.customer-payment.received";
    public const string PurchaseInvoicePosted = "billing.purchase-invoice.posted";
    public const string SupplierPaymentMade = "billing.supplier-payment.made";

    /// <summary>Sent on request to check an endpoint works. Not subscribable: it exists only as a one-off delivery.</summary>
    public const string Ping = "webhook.ping";

    public const int SchemaVersion = 1;

    public sealed record Definition(string Type, string Description, string RequiredScope);

    public static readonly IReadOnlyList<Definition> All =
    [
        new(SalesInvoicePosted, "A sales invoice was posted.", "billing:sales-invoices:read"),
        new(SalesInvoicePaid, "A sales invoice was settled in full.", "billing:sales-invoices:read"),
        new(CustomerPaymentReceived, "A customer payment was recorded.", "billing:customer-payments:read"),
        new(PurchaseInvoicePosted, "A purchase invoice was posted.", "billing:purchase-invoices:read"),
        new(SupplierPaymentMade, "A supplier payment was recorded.", "billing:supplier-payments:read"),
    ];

    public static Definition? Find(string eventType) => All.FirstOrDefault(d => d.Type == eventType);
}
