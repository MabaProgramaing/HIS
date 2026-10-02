using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;

public sealed record SupplierPaymentAllocationInput(Guid PurchaseInvoiceId, decimal Amount);

/// <summary>The AP mirror of RecordCustomerPaymentCommand -- Allocations lets one payment settle
/// several of the same supplier's invoices (spec §80 Payment Allocation).</summary>
public sealed record RecordSupplierPaymentCommand(
    Guid SupplierId,
    Guid FiscalPeriodId,
    DateOnly PaymentDate,
    Guid CashAccountId,
    string? Description,
    IReadOnlyList<SupplierPaymentAllocationInput> Allocations,
    string? PaymentReference = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:supplier-payments:write";
}
