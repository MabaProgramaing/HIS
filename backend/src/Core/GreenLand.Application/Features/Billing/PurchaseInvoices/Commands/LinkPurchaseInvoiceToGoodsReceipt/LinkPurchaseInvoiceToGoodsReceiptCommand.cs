using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.LinkPurchaseInvoiceToGoodsReceipt;

/// <summary>Links a Draft purchase invoice to the Inventory-side three-way-match record (spec
/// §6.10/§25.2) for the goods receipt it invoices, repointing the invoice's debit side at the
/// Goods-Received-Not-Invoiced account (resolved from Inventory's own posting map) instead of
/// whatever expense account it was created with -- clearing the accrual <c>Inventory.Cost.Posted.v1</c>
/// booked at receipt time instead of double-booking a fresh expense.</summary>
public sealed record LinkPurchaseInvoiceToGoodsReceiptCommand(Guid PurchaseInvoiceId, Guid PurchaseInvoiceReferenceId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:write";
}
