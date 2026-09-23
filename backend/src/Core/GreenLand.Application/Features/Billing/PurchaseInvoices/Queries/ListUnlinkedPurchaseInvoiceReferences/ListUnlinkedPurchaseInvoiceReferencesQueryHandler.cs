using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListUnlinkedPurchaseInvoiceReferences;

public sealed class ListUnlinkedPurchaseInvoiceReferencesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListUnlinkedPurchaseInvoiceReferencesQuery, Result<IReadOnlyList<UnlinkedPurchaseInvoiceReferenceDto>>>
{
    public async Task<Result<IReadOnlyList<UnlinkedPurchaseInvoiceReferenceDto>>> Handle(
        ListUnlinkedPurchaseInvoiceReferencesQuery request, CancellationToken cancellationToken)
    {
        var linkedReferenceIds = await dbContext.PurchaseInvoices.AsNoTracking()
            .Where(i => i.PurchaseInvoiceReferenceId != null)
            .Select(i => i.PurchaseInvoiceReferenceId!.Value)
            .ToListAsync(cancellationToken);

        var dtos = await dbContext.PurchaseInvoiceReferences.AsNoTracking()
            .Where(r => !linkedReferenceIds.Contains(r.Id))
            .OrderByDescending(r => r.InvoiceDate)
            .Select(r => new UnlinkedPurchaseInvoiceReferenceDto(
                r.Id, r.SupplierInvoiceNumber, r.InvoiceDate, r.InvoicedAmount, r.Currency, r.MatchStatus.ToString()))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<UnlinkedPurchaseInvoiceReferenceDto>>(dtos);
    }
}
