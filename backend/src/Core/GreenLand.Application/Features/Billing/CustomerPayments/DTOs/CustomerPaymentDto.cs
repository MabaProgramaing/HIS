namespace GreenLand.Application.Features.Billing.CustomerPayments.DTOs;

public sealed record CustomerPaymentAllocationDto(Guid SalesInvoiceId, string SalesInvoiceNumber, decimal Amount);

public sealed record CustomerPaymentDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    Guid FiscalPeriodId,
    DateOnly PaymentDate,
    string? Description,
    Guid CashAccountId,
    decimal Amount,
    decimal UnappliedAmount,
    decimal RemainingCredit,
    Guid JournalEntryId,
    string Status,
    IReadOnlyList<CustomerPaymentAllocationDto> Allocations,
    string? PaymentReference,
    string? CurrencyCode = null,
    decimal ExchangeRate = 1m,
    decimal RealizedExchangeDifference = 0m,
    Guid? CompanyId = null,
    Guid? BranchId = null);
