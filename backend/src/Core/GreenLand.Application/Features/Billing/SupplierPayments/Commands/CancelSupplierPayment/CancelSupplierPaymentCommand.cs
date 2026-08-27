using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.CancelSupplierPayment;

/// <summary>Mirrors <c>CancelCustomerPaymentCommand</c> for the AP side.</summary>
public sealed record CancelSupplierPaymentCommand(Guid Id, Guid FiscalPeriodId, DateOnly EntryDate, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:supplier-payments:cancel";
}
