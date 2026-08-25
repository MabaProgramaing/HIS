namespace GreenLand.Application.Features.Billing.CustomerPayments.DTOs;

public sealed record CustomerPaymentDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    Guid SalesInvoiceId,
    string SalesInvoiceNumber,
    DateOnly PaymentDate,
    string? Description,
    Guid CashAccountId,
    decimal Amount,
    Guid JournalEntryId);
