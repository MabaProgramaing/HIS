using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;

/// <summary>Amount may be less than the invoice's remaining balance (a partial payment) but never
/// more -- overpayment is rejected, not accepted.</summary>
public sealed record RecordSupplierPaymentCommand(Guid PurchaseInvoiceId, decimal Amount, DateOnly PaymentDate, Guid CashAccountId, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:supplier-payments:write";
}
