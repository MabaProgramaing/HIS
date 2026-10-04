using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;

public sealed record CustomerPaymentAllocationInput(Guid SalesInvoiceId, decimal Amount);

/// <summary>No permission split between recording and posting, unlike Sales Invoices -- recording
/// a payment is itself the source financial event (like a bank statement line), not a draft awaiting
/// review, so there is nothing to gate separately behind a checker permission. Allocations is the
/// "one payment settles several invoices" half of spec §80 Payment Allocation -- usually one entry
/// (paying a single invoice), but can list several of the same customer's invoices. FiscalPeriodId
/// is the period the *payment* posts into, independent of any allocated invoice's own period, since
/// a single payment can no longer assume "the invoice's period" once it may cover several invoices
/// that could span different periods. ApplyCashRounding (spec §94) lets cash counted in the policy's smallest coin
/// settle each invoice in full when it is off from the balance by less than that coin; the allocations then give the
/// cash handed over, and the difference is written off. The payment moves in the currency of the invoices it settles (all must share
/// one); ExchangeRate is that currency's rate on the payment date entered by hand, null for the recorded rate.</summary>
public sealed record RecordCustomerPaymentCommand(
    Guid CustomerId,
    Guid FiscalPeriodId,
    DateOnly PaymentDate,
    Guid CashAccountId,
    string? Description,
    IReadOnlyList<CustomerPaymentAllocationInput> Allocations,
    string? PaymentReference = null,
    decimal? ExchangeRate = null,
    bool ApplyCashRounding = false,
    Guid? BranchId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:customer-payments:write";
}
