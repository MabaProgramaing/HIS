using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetApAgingReport;

public sealed class GetApAgingReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetApAgingReportQuery, Result<ApAgingReportDto>>
{
    public async Task<Result<ApAgingReportDto>> Handle(GetApAgingReportQuery request, CancellationToken cancellationToken)
    {
        var asOfDate = request.AsOfDate ?? DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var invoices = await dbContext.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status == PurchaseInvoiceStatus.Posted || i.Status == PurchaseInvoiceStatus.PartiallyPaid)
            .Where(i => request.CompanyId == null || i.CompanyId == request.CompanyId)
            .ToListAsync(cancellationToken);

        var supplierIds = invoices.Select(i => i.SupplierId).Distinct().ToList();
        var suppliersById = await dbContext.BillingSuppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var lines = invoices
            .GroupBy(i => i.SupplierId)
            .Select(g =>
            {
                var supplier = suppliersById[g.Key];
                decimal current = 0m, days1To30 = 0m, days31To60 = 0m, days61To90 = 0m, over90 = 0m;

                foreach (var invoice in g)
                {
                    var dueDate = invoice.InvoiceDate.AddDays(supplier.PaymentTermsDays);
                    var daysOverdue = asOfDate.DayNumber - dueDate.DayNumber;

                    if (daysOverdue <= 0) current += invoice.BaseBalance;
                    else if (daysOverdue <= 30) days1To30 += invoice.BaseBalance;
                    else if (daysOverdue <= 60) days31To60 += invoice.BaseBalance;
                    else if (daysOverdue <= 90) days61To90 += invoice.BaseBalance;
                    else over90 += invoice.BaseBalance;
                }

                var total = current + days1To30 + days31To60 + days61To90 + over90;
                return new SupplierAgingLineDto(supplier.Id, supplier.Code, supplier.Name, new AgingBucketsDto(current, days1To30, days31To60, days61To90, over90, total));
            })
            .OrderBy(l => l.SupplierCode)
            .ToList();

        var totals = new AgingBucketsDto(
            lines.Sum(l => l.Buckets.Current), lines.Sum(l => l.Buckets.Days1To30), lines.Sum(l => l.Buckets.Days31To60),
            lines.Sum(l => l.Buckets.Days61To90), lines.Sum(l => l.Buckets.Over90), lines.Sum(l => l.Buckets.Total));

        return Result.Success(new ApAgingReportDto(asOfDate, lines, totals));
    }
}
