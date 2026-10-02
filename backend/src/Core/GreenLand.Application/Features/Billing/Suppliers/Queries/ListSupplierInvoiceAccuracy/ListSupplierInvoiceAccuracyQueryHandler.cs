using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PurchaseInvoices;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Suppliers.Queries.ListSupplierInvoiceAccuracy;

public sealed class ListSupplierInvoiceAccuracyQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSupplierInvoiceAccuracyQuery, Result<IReadOnlyList<SupplierInvoiceAccuracyDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierInvoiceAccuracyDto>>> Handle(
        ListSupplierInvoiceAccuracyQuery request, CancellationToken cancellationToken)
    {
        var suppliers = await dbContext.BillingSuppliers.AsNoTracking().OrderBy(s => s.Code).ToListAsync(cancellationToken);

        // A cancelled invoice was withdrawn before it ever counted; everything else is a real attempt to bill.
        var invoices = await dbContext.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status != PurchaseInvoiceStatus.Cancelled)
            .ToListAsync(cancellationToken);

        var referenceIds = invoices
            .Where(i => i.PurchaseInvoiceReferenceId is not null)
            .Select(i => i.PurchaseInvoiceReferenceId!.Value)
            .Distinct()
            .ToList();

        var references = referenceIds.Count == 0
            ? []
            : await dbContext.PurchaseInvoiceReferences.AsNoTracking()
                .Where(r => referenceIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, cancellationToken);

        var rows = new List<SupplierInvoiceAccuracyDto>();

        foreach (var supplier in suppliers)
        {
            var considered = invoices.Where(i => i.SupplierId == supplier.Id).ToList();
            int clean = 0, overridden = 0, open = 0;

            foreach (var invoice in considered)
            {
                var reference = invoice.PurchaseInvoiceReferenceId is { } id && references.TryGetValue(id, out var found) ? found : null;

                switch (PurchaseMatchPolicy.Evaluate(invoice, reference).Outcome)
                {
                    case PurchaseMatchOutcome.Clean: clean++; break;
                    case PurchaseMatchOutcome.Overridden: overridden++; break;
                    case PurchaseMatchOutcome.Variance: open++; break;
                }
            }

            var linked = clean + overridden + open;

            rows.Add(new SupplierInvoiceAccuracyDto(
                supplier.Id, supplier.Code, supplier.Name, considered.Count, linked, clean, overridden, open,
                linked == 0 ? null : Math.Round(clean * 100m / linked, 1)));
        }

        return Result.Success<IReadOnlyList<SupplierInvoiceAccuracyDto>>(rows);
    }
}
