using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RefundCustomerCredit;

/// <summary>Pays a previously-recorded advance's <see cref="Domain.Entities.Billing.CustomerPayment.RemainingCredit"/>
/// back out as cash instead of ever applying it to an invoice (spec §81 Refund Engine's Customer
/// Refund). Posts its own Journal Entry (Dr the advance's own account, Cr the caller-chosen cash
/// account) rather than reusing the advance's original entry, which stays untouched -- the same
/// shape as <see cref="GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit.ApplyCustomerCreditCommand"/>,
/// just paying cash out instead of settling an invoice.</summary>
public sealed record RefundCustomerCreditCommand(
    Guid CustomerPaymentId,
    decimal Amount,
    Guid CashAccountId,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description,
    decimal? ExchangeRate = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:customer-payments:write";
}
