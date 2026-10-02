using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PurchaseInvoices.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListSupplierDebitNotes;

public sealed class ListSupplierDebitNotesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSupplierDebitNotesQuery, Result<IReadOnlyList<SupplierDebitNoteDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierDebitNoteDto>>> Handle(ListSupplierDebitNotesQuery request, CancellationToken cancellationToken)
    {
        var debitNotes = await dbContext.SupplierDebitNotes.AsNoTracking()
            .Where(n => n.PurchaseInvoiceId == request.PurchaseInvoiceId)
            .OrderByDescending(n => n.DebitNoteDate)
            .ThenByDescending(n => n.Number)
            .Select(n => new SupplierDebitNoteDto(
                n.Id, n.Number, n.PurchaseInvoiceId, n.SupplierId, n.DebitNoteDate, n.Description, n.Amount, n.Status, n.JournalEntryId, n.TaxAmount))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SupplierDebitNoteDto>>(debitNotes);
    }
}
