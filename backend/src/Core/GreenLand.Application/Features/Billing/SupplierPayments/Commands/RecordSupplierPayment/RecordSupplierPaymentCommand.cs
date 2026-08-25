using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;

public sealed record RecordSupplierPaymentCommand(Guid PurchaseInvoiceId, DateOnly PaymentDate, Guid CashAccountId, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:supplier-payments:write";
}
