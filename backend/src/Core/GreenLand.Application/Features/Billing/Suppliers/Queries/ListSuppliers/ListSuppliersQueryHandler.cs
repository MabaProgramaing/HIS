using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Suppliers.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Suppliers.Queries.ListSuppliers;

public sealed class ListSuppliersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSuppliersQuery, Result<IReadOnlyList<SupplierDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierDto>>> Handle(ListSuppliersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.BillingSuppliers.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        var suppliers = await query.OrderBy(s => s.Code).ToListAsync(cancellationToken);

        // What is owed to each supplier right now, so the screen can show it against the limit.
        var openPayables = (await dbContext.PurchaseInvoices.AsNoTracking()
                .Where(i => i.Status == PurchaseInvoiceStatus.Posted || i.Status == PurchaseInvoiceStatus.PartiallyPaid)
                .Select(i => new { i.SupplierId, i.BaseAmount, i.BaseAmountSettled })
                .ToListAsync(cancellationToken))
            .GroupBy(i => i.SupplierId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.BaseAmount - i.BaseAmountSettled));

        return Result.Success<IReadOnlyList<SupplierDto>>(suppliers
            .Select(s => new SupplierDto(
                s.Id, s.Code, s.Name, s.Email, s.PaymentTermsDays, s.IsActive,
                s.ProcurementStatus.ToString(), s.ProcurementStatusReason, s.PurchaseLimit, openPayables.GetValueOrDefault(s.Id), s.CurrencyCode))
            .ToList());
    }
}
