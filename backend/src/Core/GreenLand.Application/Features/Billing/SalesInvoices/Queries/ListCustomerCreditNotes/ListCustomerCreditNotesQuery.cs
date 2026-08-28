using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesInvoices.DTOs;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListCustomerCreditNotes;

/// <summary>Lists every Customer Credit Note issued against one invoice -- so the frontend can show
/// what's already been issued (and offer to cancel a Posted one) without a dedicated ledger screen.</summary>
public sealed record ListCustomerCreditNotesQuery(Guid SalesInvoiceId) : IQuery<Result<IReadOnlyList<CustomerCreditNoteDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:read";
}
