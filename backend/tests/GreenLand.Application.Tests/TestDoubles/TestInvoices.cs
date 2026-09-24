using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>A Draft invoice with a single untaxed line for <paramref name="amount"/> -- for tests about
/// payments, credit notes, aging and the like, which need an invoice for a given total but not its lines.</summary>
public static class TestInvoices
{
    public static SalesInvoice Sales(
        Func<Guid, string> numberFactory, Guid customerId, Guid fiscalPeriodId, DateOnly invoiceDate,
        Guid receivableAccountId, Guid revenueAccountId, decimal amount, string? description = null)
    {
        var invoice = SalesInvoice.Create(
            numberFactory, customerId, fiscalPeriodId, invoiceDate, receivableAccountId, revenueAccountId, description: description);
        invoice.AddLine(null, description ?? "Services", 1m, amount);
        return invoice;
    }

    public static PurchaseInvoice Purchase(
        Func<Guid, string> numberFactory, Guid supplierId, Guid fiscalPeriodId, DateOnly invoiceDate,
        Guid payableAccountId, Guid expenseAccountId, decimal amount, string? description = null, string? supplierInvoiceNumber = null)
    {
        var invoice = PurchaseInvoice.Create(
            numberFactory, supplierId, fiscalPeriodId, invoiceDate, payableAccountId, expenseAccountId,
            description: description, supplierInvoiceNumber: supplierInvoiceNumber);
        invoice.AddLine(null, description ?? "Goods", 1m, amount);
        return invoice;
    }

    public static SalesInvoiceLineInput SalesLine(decimal amount) => new(null, "Services", 1m, amount, null, 0m, null, null, null);

    public static PurchaseInvoiceLineInput PurchaseLine(decimal amount) => new(null, "Goods", 1m, amount, null, 0m, null, null, null);
}
