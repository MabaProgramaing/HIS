using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetCashForecast;

public sealed class GetCashForecastQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, ICurrentUserService currentUser)
    : IRequestHandler<GetCashForecastQuery, Result<CashForecastDto>>
{
    public async Task<Result<CashForecastDto>> Handle(GetCashForecastQuery request, CancellationToken cancellationToken)
    {
        var asOfDate = request.AsOfDate ?? DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var bankAccounts = await dbContext.BankAccounts.AsNoTracking().Where(a => a.IsActive).OrderBy(a => a.Code).ToListAsync(cancellationToken);
        var glAccountIds = bankAccounts.Select(a => a.GlAccountId).Distinct().ToList();

        var postedOrReversedEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed) && e.EntryDate <= asOfDate)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        // Materialize then aggregate in memory rather than a GroupBy translated to SQL -- the same
        // reasoning behind every other reporting handler's pattern this session.
        var glLines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => glAccountIds.Contains(l.AccountId) && postedOrReversedEntryIds.Contains(l.JournalEntryId))
            .Select(l => new { l.AccountId, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount })
            .ToListAsync(cancellationToken);

        var balanceByGlAccount = glLines
            .GroupBy(l => l.AccountId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.BaseCurrencyDebitAmount) - g.Sum(l => l.BaseCurrencyCreditAmount));

        var bankPositions = bankAccounts
            .Select(a => new BankAccountPositionDto(a.Id, a.Code, a.Name, balanceByGlAccount.GetValueOrDefault(a.GlAccountId)))
            .ToList();

        var currentCashPosition = bankPositions.Sum(p => p.BookBalance);

        var salesInvoices = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.Status == SalesInvoiceStatus.Posted || i.Status == SalesInvoiceStatus.PartiallyPaid)
            .ToListAsync(cancellationToken);

        var customerIds = salesInvoices.Select(i => i.CustomerId).Distinct().ToList();
        var customersById = await dbContext.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var scheduledReceipts = BucketByDueDate(
            salesInvoices.Select(i => (i.BaseBalance, DueDate: i.InvoiceDate.AddDays(customersById[i.CustomerId].PaymentTermsDays))), asOfDate);

        var purchaseInvoices = await dbContext.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status == PurchaseInvoiceStatus.Posted || i.Status == PurchaseInvoiceStatus.PartiallyPaid)
            .ToListAsync(cancellationToken);

        var supplierIds = purchaseInvoices.Select(i => i.SupplierId).Distinct().ToList();
        var suppliersById = await dbContext.BillingSuppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var scheduledPayments = BucketByDueDate(
            purchaseInvoices.Select(i => (i.BaseBalance, DueDate: i.InvoiceDate.AddDays(suppliersById[i.SupplierId].PaymentTermsDays))), asOfDate);

        var netCashFlow = new CashForecastBucketDto(
            scheduledReceipts.Overdue - scheduledPayments.Overdue,
            scheduledReceipts.Due0To30 - scheduledPayments.Due0To30,
            scheduledReceipts.Due31To60 - scheduledPayments.Due31To60,
            scheduledReceipts.Due61To90 - scheduledPayments.Due61To90,
            scheduledReceipts.DueOver90 - scheduledPayments.DueOver90,
            scheduledReceipts.Total - scheduledPayments.Total);

        var projected = new ProjectedCashPositionDto(
            currentCashPosition + netCashFlow.Overdue + netCashFlow.Due0To30,
            currentCashPosition + netCashFlow.Overdue + netCashFlow.Due0To30 + netCashFlow.Due31To60,
            currentCashPosition + netCashFlow.Overdue + netCashFlow.Due0To30 + netCashFlow.Due31To60 + netCashFlow.Due61To90);

        var canSeeBalances = currentUser.HasPermission(Security.SensitiveFinancialPermissions.ViewBankBalance);

        return Result.Success(new CashForecastDto(
            asOfDate, canSeeBalances ? currentCashPosition : null, canSeeBalances ? bankPositions : [],
            scheduledReceipts, scheduledPayments, netCashFlow, canSeeBalances ? projected : null));
    }

    private static CashForecastBucketDto BucketByDueDate(IEnumerable<(decimal Balance, DateOnly DueDate)> items, DateOnly asOfDate)
    {
        decimal overdue = 0m, due0To30 = 0m, due31To60 = 0m, due61To90 = 0m, dueOver90 = 0m;

        foreach (var (balance, dueDate) in items)
        {
            var daysUntilDue = dueDate.DayNumber - asOfDate.DayNumber;

            if (daysUntilDue <= 0) overdue += balance;
            else if (daysUntilDue <= 30) due0To30 += balance;
            else if (daysUntilDue <= 60) due31To60 += balance;
            else if (daysUntilDue <= 90) due61To90 += balance;
            else dueOver90 += balance;
        }

        return new CashForecastBucketDto(overdue, due0To30, due31To60, due61To90, dueOver90, overdue + due0To30 + due31To60 + due61To90 + dueOver90);
    }
}
