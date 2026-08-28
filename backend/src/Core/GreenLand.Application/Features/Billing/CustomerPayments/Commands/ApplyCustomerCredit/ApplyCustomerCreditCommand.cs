using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit;

/// <summary>Draws down a previously-recorded advance's <see cref="Domain.Entities.Billing.CustomerPayment.RemainingCredit"/>
/// against a Posted/PartiallyPaid invoice of the same customer -- the completion of spec §80's
/// "payment on account" concept the advance-recording command left unfinished. Posts its own Journal
/// Entry (Dr the advance's own account, Cr the invoice's receivable account) rather than reusing the
/// advance's original entry, which stays untouched. The caller chooses which period this new entry
/// posts into, same rationale as journal entry reversal and payment cancellation: the advance's own
/// period may have closed since it was recorded.</summary>
public sealed record ApplyCustomerCreditCommand(
    Guid CustomerPaymentId,
    Guid SalesInvoiceId,
    decimal Amount,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:customer-payments:write";
}
