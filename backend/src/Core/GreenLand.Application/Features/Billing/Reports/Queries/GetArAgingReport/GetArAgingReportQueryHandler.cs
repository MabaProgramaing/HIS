using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetArAgingReport;

public sealed class GetArAgingReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetArAgingReportQuery, Result<ArAgingReportDto>>
{
    public async Task<Result<ArAgingReportDto>> Handle(GetArAgingReportQuery request, CancellationToken cancellationToken)
    {
        var asOfDate = request.AsOfDate ?? DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var invoices = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.Status == SalesInvoiceStatus.Posted || i.Status == SalesInvoiceStatus.PartiallyPaid)
            .Where(i => request.CompanyId == null || i.CompanyId == request.CompanyId)
            .ToListAsync(cancellationToken);

        var customerIds = invoices.Select(i => i.CustomerId).Distinct().ToList();
        var customersById = await dbContext.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var lines = invoices
            .GroupBy(i => i.CustomerId)
            .Select(g =>
            {
                var customer = customersById[g.Key];
                decimal current = 0m, days1To30 = 0m, days31To60 = 0m, days61To90 = 0m, over90 = 0m;

                foreach (var invoice in g)
                {
                    var dueDate = invoice.InvoiceDate.AddDays(customer.PaymentTermsDays);
                    var daysOverdue = asOfDate.DayNumber - dueDate.DayNumber;

                    if (daysOverdue <= 0) current += invoice.BaseBalance;
                    else if (daysOverdue <= 30) days1To30 += invoice.BaseBalance;
                    else if (daysOverdue <= 60) days31To60 += invoice.BaseBalance;
                    else if (daysOverdue <= 90) days61To90 += invoice.BaseBalance;
                    else over90 += invoice.BaseBalance;
                }

                var total = current + days1To30 + days31To60 + days61To90 + over90;
                return new CustomerAgingLineDto(customer.Id, customer.Code, customer.Name, new AgingBucketsDto(current, days1To30, days31To60, days61To90, over90, total));
            })
            .OrderBy(l => l.CustomerCode)
            .ToList();

        var totals = new AgingBucketsDto(
            lines.Sum(l => l.Buckets.Current), lines.Sum(l => l.Buckets.Days1To30), lines.Sum(l => l.Buckets.Days31To60),
            lines.Sum(l => l.Buckets.Days61To90), lines.Sum(l => l.Buckets.Over90), lines.Sum(l => l.Buckets.Total));

        return Result.Success(new ArAgingReportDto(asOfDate, lines, totals));
    }
}
