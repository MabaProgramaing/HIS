using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.DTOs;

public sealed record SupplierDebitNoteDto(
    Guid Id,
    string Number,
    Guid PurchaseInvoiceId,
    Guid SupplierId,
    DateOnly DebitNoteDate,
    string? Description,
    decimal Amount,
    SupplierDebitNoteStatus Status,
    Guid JournalEntryId,
    decimal TaxAmount);
