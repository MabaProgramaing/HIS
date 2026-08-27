using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.SalesInvoices.DTOs;

public sealed record SalesInvoiceDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    string? Description,
    Guid ReceivableAccountId,
    Guid RevenueAccountId,
    decimal Amount,
    decimal AmountPaid,
    decimal AmountCredited,
    decimal Balance,
    SalesInvoiceStatus Status,
    Guid? JournalEntryId,
    Guid? VoidJournalEntryId,
    Guid? SalespersonId);
