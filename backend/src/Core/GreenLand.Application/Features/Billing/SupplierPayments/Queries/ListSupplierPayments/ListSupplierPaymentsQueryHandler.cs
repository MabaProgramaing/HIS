using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SupplierPayments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Queries.ListSupplierPayments;

public sealed class ListSupplierPaymentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSupplierPaymentsQuery, Result<IReadOnlyList<SupplierPaymentDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierPaymentDto>>> Handle(ListSupplierPaymentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SupplierPayments.AsNoTracking();

        if (request.SupplierId is { } supplierId)
            query = query.Where(p => p.SupplierId == supplierId);

        var payments = await query
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Number)
            .Join(dbContext.BillingSuppliers.AsNoTracking(), p => p.SupplierId, s => s.Id, (p, s) => new { Payment = p, s.Code, s.Name })
            .Join(dbContext.PurchaseInvoices.AsNoTracking(), x => x.Payment.PurchaseInvoiceId, i => i.Id, (x, i) => new SupplierPaymentDto(
                x.Payment.Id, x.Payment.Number, x.Payment.SupplierId, x.Code, x.Name, x.Payment.PurchaseInvoiceId, i.Number,
                x.Payment.PaymentDate, x.Payment.Description, x.Payment.CashAccountId, x.Payment.Amount, x.Payment.JournalEntryId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SupplierPaymentDto>>(payments);
    }
}
