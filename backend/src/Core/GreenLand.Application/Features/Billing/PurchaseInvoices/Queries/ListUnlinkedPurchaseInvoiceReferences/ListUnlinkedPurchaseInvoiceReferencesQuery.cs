using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListUnlinkedPurchaseInvoiceReferences;

public sealed record UnlinkedPurchaseInvoiceReferenceDto(
    Guid Id,
    string SupplierInvoiceNumber,
    DateOnly InvoiceDate,
    decimal InvoicedAmount,
    string? Currency,
    string MatchStatus);

/// <summary>Lists Inventory's own three-way-match records (spec §6.10) that no Billing purchase
/// invoice has linked yet -- what <c>LinkPurchaseInvoiceToGoodsReceiptCommand</c> needs a picker
/// over, so a user isn't asked to paste a raw id.</summary>
public sealed record ListUnlinkedPurchaseInvoiceReferencesQuery : IQuery<Result<IReadOnlyList<UnlinkedPurchaseInvoiceReferenceDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:read";
}
