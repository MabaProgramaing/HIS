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
        var query = dbContext.SupplierPayments.AsNoTracking().Include(p => p.Allocations).Include(p => p.CreditApplications).Include(p => p.Refunds).AsQueryable();

        if (request.SupplierId is { } supplierId)
            query = query.Where(p => p.SupplierId == supplierId);

        if (request.BranchId is { } branchId)
            query = query.Where(p => p.BranchId == branchId);

        if (request.CompanyId is { } companyId)
            query = query.Where(p => p.CompanyId == companyId);

        var payments = await query
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Number)
            .ToListAsync(cancellationToken);

        var supplierIds = payments.Select(p => p.SupplierId).Distinct().ToList();
        var suppliersById = await dbContext.BillingSuppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => (s.Code, s.Name), cancellationToken);

        var invoiceIds = payments.SelectMany(p => p.Allocations).Select(a => a.PurchaseInvoiceId).Distinct().ToList();
        var invoiceNumbersById = await dbContext.PurchaseInvoices.AsNoTracking()
            .Where(i => invoiceIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Number, cancellationToken);

        var dtos = payments.Select(p => new SupplierPaymentDto(
            p.Id, p.Number, p.SupplierId, suppliersById[p.SupplierId].Code, suppliersById[p.SupplierId].Name, p.FiscalPeriodId,
            p.PaymentDate, p.Description, p.CashAccountId, p.Amount, p.UnappliedAmount, p.RemainingCredit, p.JournalEntryId, p.Status.ToString(),
            p.Allocations.Select(a => new SupplierPaymentAllocationDto(a.PurchaseInvoiceId, invoiceNumbersById[a.PurchaseInvoiceId], a.Amount)).ToList(),
            p.PaymentReference, p.CurrencyCode, p.ExchangeRate, p.RealizedExchangeDifference, p.CompanyId, p.BranchId))
            .ToList();

        return Result.Success<IReadOnlyList<SupplierPaymentDto>>(dtos);
    }
}
