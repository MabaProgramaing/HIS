using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.ApplySupplierCredit;

/// <summary>Mirrors <c>ApplyCustomerCreditCommand</c> for the AP side.</summary>
public sealed record ApplySupplierCreditCommand(
    Guid SupplierPaymentId,
    Guid PurchaseInvoiceId,
    decimal Amount,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:supplier-payments:write";
}
