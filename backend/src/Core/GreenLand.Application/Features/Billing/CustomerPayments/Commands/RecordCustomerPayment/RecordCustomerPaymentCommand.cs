using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;

/// <summary>No permission split between recording and posting, unlike Sales Invoices -- recording
/// a payment is itself the source financial event (like a bank statement line), not a draft awaiting
/// review, so there is nothing to gate separately behind a checker permission.</summary>
public sealed record RecordCustomerPaymentCommand(Guid SalesInvoiceId, DateOnly PaymentDate, Guid CashAccountId, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:customer-payments:write";
}
