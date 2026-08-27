using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PurchaseInvoices.DTOs;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListSupplierDebitNotes;

/// <summary>Mirrors <c>ListCustomerCreditNotesQuery</c> for the AP side.</summary>
public sealed record ListSupplierDebitNotesQuery(Guid PurchaseInvoiceId) : IQuery<Result<IReadOnlyList<SupplierDebitNoteDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:read";
}
