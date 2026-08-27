using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CancelSupplierDebitNote;

/// <summary>Mirrors <c>CancelCustomerCreditNoteCommand</c> for the AP side.</summary>
public sealed record CancelSupplierDebitNoteCommand(Guid Id, Guid FiscalPeriodId, DateOnly EntryDate, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:post";
}
