using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;

public sealed record SupplierPaymentAllocationInput(Guid PurchaseInvoiceId, decimal Amount);

/// <summary>The AP mirror of RecordCustomerPaymentCommand -- Allocations lets one payment settle
/// several of the same supplier's invoices (spec §80 Payment Allocation). Same currency rule too: the payment moves
/// in its invoices' shared currency, at ExchangeRate if entered by hand, else the recorded rate on the payment date.</summary>
public sealed record RecordSupplierPaymentCommand(
    Guid SupplierId,
    Guid FiscalPeriodId,
    DateOnly PaymentDate,
    Guid CashAccountId,
    string? Description,
    IReadOnlyList<SupplierPaymentAllocationInput> Allocations,
    string? PaymentReference = null,
    decimal? ExchangeRate = null,
    Guid? BranchId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:supplier-payments:write";
}
