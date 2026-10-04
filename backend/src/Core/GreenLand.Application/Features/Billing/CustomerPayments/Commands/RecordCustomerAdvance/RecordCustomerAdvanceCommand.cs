using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerAdvance;

/// <summary>Records a payment received from a customer with no invoice to allocate it against yet
/// -- a deposit, prepayment, or overpayment held "on account" (spec §80's leftover-credit concept,
/// spec §13's Credit Management "Available Credit"). Deliberately a separate command from
/// <c>RecordCustomerPaymentCommand</c> rather than an optional leftover on that one: keeps the
/// normal allocate-to-invoices flow's shape untouched, and there is no way (yet) to later apply
/// this advance to a future invoice -- it only records the advance correctly in the ledger
/// (Dr Cash, Cr the caller-chosen advance/on-account liability account) and shows up on the
/// customer's payment history.</summary>
/// <param name="CurrencyCode">The currency the advance was paid in (spec §44); null for the base currency. It is held in
/// that currency and settles invoices in it.</param>
public sealed record RecordCustomerAdvanceCommand(
    Guid CustomerId,
    Guid FiscalPeriodId,
    DateOnly PaymentDate,
    Guid CashAccountId,
    Guid AdvanceAccountId,
    decimal Amount,
    string? Description,
    string? PaymentReference = null,
    Guid? CompanyId = null,
    Guid? BranchId = null,
    string? CurrencyCode = null,
    decimal? ExchangeRate = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:customer-payments:write";
}
