using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.CancelCustomerPayment;

/// <summary>Undoes a mistakenly-recorded payment: reverses its journal entry (mirroring the plain
/// Reverse Journal Entry command) and rolls back the amount paid on every invoice it was allocated
/// against. The caller chooses which period the reversal posts into -- usually the current open
/// period, not necessarily the payment's own period, since that one may have been closed since. A
/// distinct permission from recording a payment, the same maker-checker-style separation journal
/// entries use for reversal.</summary>
public sealed record CancelCustomerPaymentCommand(Guid Id, Guid FiscalPeriodId, DateOnly EntryDate, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:customer-payments:cancel";
}
