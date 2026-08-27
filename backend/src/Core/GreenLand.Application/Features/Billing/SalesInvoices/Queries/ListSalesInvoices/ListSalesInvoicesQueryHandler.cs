using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesInvoices.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListSalesInvoices;

public sealed class ListSalesInvoicesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalesInvoicesQuery, Result<IReadOnlyList<SalesInvoiceDto>>>
{
    public async Task<Result<IReadOnlyList<SalesInvoiceDto>>> Handle(ListSalesInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalesInvoices.AsNoTracking();

        if (request.CustomerId is { } customerId)
            query = query.Where(i => i.CustomerId == customerId);

        // Order before projecting to the DTO -- EF can't translate an OrderBy over a member of a
        // record just constructed in the same query (it did here originally: an OrderByDescending
        // after .Join(...resultSelector: new SalesInvoiceDto(...)) threw at runtime, not build time,
        // since it's only caught when the query actually compiles).
        var invoices = await query
            .OrderByDescending(i => i.InvoiceDate)
            .ThenByDescending(i => i.Number)
            .Join(dbContext.Customers.AsNoTracking(), i => i.CustomerId, c => c.Id, (i, c) => new SalesInvoiceDto(
                i.Id, i.Number, i.CustomerId, c.Code, c.Name, i.FiscalPeriodId, i.InvoiceDate, i.Description,
                i.ReceivableAccountId, i.RevenueAccountId, i.Amount, i.AmountPaid, i.AmountCredited, i.Amount - i.AmountPaid - i.AmountCredited,
                i.Status, i.JournalEntryId, i.VoidJournalEntryId, i.SalespersonId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SalesInvoiceDto>>(invoices);
    }
}
