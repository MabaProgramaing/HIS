namespace GreenLand.Application.Features.Billing.CustomerPayments.DTOs;

public sealed record CustomerPaymentAllocationDto(Guid SalesInvoiceId, string SalesInvoiceNumber, decimal Amount);

public sealed record CustomerPaymentDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    DateOnly PaymentDate,
    string? Description,
    Guid CashAccountId,
    decimal Amount,
    Guid JournalEntryId,
    IReadOnlyList<CustomerPaymentAllocationDto> Allocations);
