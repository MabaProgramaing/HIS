using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RefundSupplierCredit;

/// <summary>Mirrors <c>RefundCustomerCreditCommand</c> for the AP side (spec §81's Supplier Refund)
/// -- cash received back from a supplier for an advance that turned out not to be needed against
/// any invoice.</summary>
public sealed record RefundSupplierCreditCommand(
    Guid SupplierPaymentId,
    decimal Amount,
    Guid CashAccountId,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description,
    decimal? ExchangeRate = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:supplier-payments:write";
}
