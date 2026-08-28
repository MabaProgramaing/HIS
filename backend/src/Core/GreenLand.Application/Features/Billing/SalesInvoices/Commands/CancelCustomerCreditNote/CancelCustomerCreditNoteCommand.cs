using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelCustomerCreditNote;

/// <summary>Undoes a mistakenly-issued Customer Credit Note: reverses its Journal Entry and rolls
/// back the target invoice's <see cref="Domain.Entities.Billing.SalesInvoice.AmountCredited"/>,
/// mirroring <c>CancelCustomerPaymentCommand</c>'s shape exactly. The caller chooses which period
/// this new reversal posts into -- the credit note's own period may have closed since it was
/// issued.</summary>
public sealed record CancelCustomerCreditNoteCommand(Guid Id, Guid FiscalPeriodId, DateOnly EntryDate, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:post";
}
