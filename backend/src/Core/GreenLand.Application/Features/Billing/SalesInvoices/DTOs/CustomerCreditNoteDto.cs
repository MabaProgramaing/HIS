using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.SalesInvoices.DTOs;

public sealed record CustomerCreditNoteDto(
    Guid Id,
    string Number,
    Guid SalesInvoiceId,
    Guid CustomerId,
    DateOnly CreditNoteDate,
    string? Description,
    decimal Amount,
    CustomerCreditNoteStatus Status,
    Guid JournalEntryId,
    decimal TaxAmount);
