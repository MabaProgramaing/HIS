using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PurchaseInvoices.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListPurchaseInvoices;

public sealed class ListPurchaseInvoicesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPurchaseInvoicesQuery, Result<IReadOnlyList<PurchaseInvoiceDto>>>
{
    public async Task<Result<IReadOnlyList<PurchaseInvoiceDto>>> Handle(ListPurchaseInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PurchaseInvoices.AsNoTracking();

        if (request.SupplierId is { } supplierId)
            query = query.Where(i => i.SupplierId == supplierId);

        // Order before projecting to the DTO -- EF can't translate an OrderBy over a member of a
        // record just constructed in the same query (the AR equivalent of this handler shipped with
        // that bug; ordering the raw entity here avoids repeating it).
        var invoices = await query
            .OrderByDescending(i => i.InvoiceDate)
            .ThenByDescending(i => i.Number)
            .Join(dbContext.BillingSuppliers.AsNoTracking(), i => i.SupplierId, s => s.Id, (i, s) => new PurchaseInvoiceDto(
                i.Id, i.Number, i.SupplierId, s.Code, s.Name, i.FiscalPeriodId, i.InvoiceDate, i.Description,
                i.PayableAccountId, i.ExpenseAccountId, i.Amount, i.AmountPaid, i.AmountCredited, i.Amount - i.AmountPaid - i.AmountCredited,
                i.Status, i.JournalEntryId, i.VoidJournalEntryId, i.PurchaseInvoiceReferenceId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PurchaseInvoiceDto>>(invoices);
    }
}
