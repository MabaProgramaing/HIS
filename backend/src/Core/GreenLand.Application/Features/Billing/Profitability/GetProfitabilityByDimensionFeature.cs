using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Security;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Profitability;

/// <summary>
/// The dimensions a profitability analysis can be cut by (spec §76). Only the ones carried on a journal line are
/// here: Customer, Product, Item Category, Supplier and Salesperson are not on the ledger line, so cutting by them
/// needs the cost attributed back to the source document first -- a separate decision, not part of this report.
/// </summary>
public enum ProfitabilityDimension
{
    Branch,
    Department,
    Project,
    CostCenter,
    ProfitCenter,
    BusinessUnit,
    SalesChannel,
}

/// <summary>
/// One row of the analysis. A null <see cref="Id"/> is postings carrying no value for the dimension, pooled rather
/// than dropped, so the rows add back to the whole. Cost, margin and net profit are null for viewers without the
/// §61 grant, the same way the dashboard withholds them.
/// </summary>
public sealed record ProfitabilityLineDto(
    Guid? Id,
    string? Code,
    string? Name,
    decimal Revenue,
    decimal? CostOfSales,
    decimal? GrossProfit,
    decimal? GrossMarginPercent,
    decimal OtherExpenses,
    decimal? NetProfit);

/// <summary>Spec §76: profitability of posted activity by one dimension over a date range.</summary>
public sealed record GetProfitabilityByDimensionQuery(ProfitabilityDimension Dimension, DateOnly From, DateOnly To)
    : IQuery<Result<IReadOnlyList<ProfitabilityLineDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:profitability:read";
}

/// <summary>
/// Definitions match the financial dashboard, so the two never disagree: revenue is the Revenue accounts' net credit,
/// cost of sales is the accounts Inventory's posting map uses for consumed stock, and other expenses are every other
/// Expense account. Gross profit is revenue less cost of sales; net profit also deducts other expenses.
/// </summary>
public sealed class GetProfitabilityByDimensionQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetProfitabilityByDimensionQuery, Result<IReadOnlyList<ProfitabilityLineDto>>>
{
    public async Task<Result<IReadOnlyList<ProfitabilityLineDto>>> Handle(GetProfitabilityByDimensionQuery request, CancellationToken cancellationToken)
    {
        if (request.From > request.To)
            return Result.Failure<IReadOnlyList<ProfitabilityLineDto>>(
                Error.Validation("Profitability.InvalidRange", "The start date must be on or before the end date."));

        var accountTypes = await dbContext.Accounts.AsNoTracking()
            .ToDictionaryAsync(a => a.Id, a => a.Type, cancellationToken);

        var costOfSalesAccounts = (await dbContext.InventoryPostingAccountMaps.AsNoTracking()
                .Where(m => m.IsActive && (m.Purpose == InventoryPostingPurpose.ConsumptionExpense || m.Purpose == InventoryPostingPurpose.CostOfGoodsSold))
                .Select(m => m.AccountId)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        // All seven dimension keys are read once and the one asked for is picked in memory, which keeps a single
        // query for every dimension instead of seven near-identical ones.
        var lines = await (
                from l in dbContext.JournalEntryLines.AsNoTracking()
                join e in dbContext.JournalEntries.AsNoTracking() on l.JournalEntryId equals e.Id
                where (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed)
                    && e.EntryDate >= request.From && e.EntryDate <= request.To
                select new
                {
                    l.AccountId,
                    Debit = l.BaseCurrencyDebitAmount,
                    Credit = l.BaseCurrencyCreditAmount,
                    l.BranchId,
                    l.DepartmentId,
                    l.ProjectId,
                    l.CostCenterId,
                    l.ProfitCenterId,
                    l.BusinessUnitId,
                    l.SalesChannelId,
                })
            .ToListAsync(cancellationToken);

        var groups = lines
            .Select(l => new
            {
                Key = request.Dimension switch
                {
                    ProfitabilityDimension.Branch => l.BranchId,
                    ProfitabilityDimension.Department => l.DepartmentId,
                    ProfitabilityDimension.Project => l.ProjectId,
                    ProfitabilityDimension.CostCenter => l.CostCenterId,
                    ProfitabilityDimension.ProfitCenter => l.ProfitCenterId,
                    ProfitabilityDimension.BusinessUnit => l.BusinessUnitId,
                    ProfitabilityDimension.SalesChannel => l.SalesChannelId,
                    _ => null,
                },
                Revenue = accountTypes.TryGetValue(l.AccountId, out var t) && t == AccountType.Revenue ? l.Credit - l.Debit : 0m,
                CostOfSales = costOfSalesAccounts.Contains(l.AccountId) ? l.Debit - l.Credit : 0m,
                OtherExpenses = accountTypes.TryGetValue(l.AccountId, out var t2) && t2 == AccountType.Expense && !costOfSalesAccounts.Contains(l.AccountId)
                    ? l.Debit - l.Credit
                    : 0m,
            })
            .GroupBy(x => x.Key)
            .Select(g => new
            {
                Id = g.Key,
                Revenue = g.Sum(x => x.Revenue),
                CostOfSales = g.Sum(x => x.CostOfSales),
                OtherExpenses = g.Sum(x => x.OtherExpenses),
            })
            .ToList();

        var names = await ReferenceNamesAsync(request.Dimension, cancellationToken);

        var visibility = new
        {
            Cost = currentUser.HasPermission(SensitiveFinancialPermissions.ViewCost),
            Margin = currentUser.HasPermission(SensitiveFinancialPermissions.ViewMargin),
            NetProfit = currentUser.HasPermission(SensitiveFinancialPermissions.ViewNetProfit),
        };

        var rows = groups
            .Select(g =>
            {
                string? code = null, name = null;

                if (g.Id is { } id && names.TryGetValue(id, out var n))
                    (code, name) = n;

                var grossProfit = g.Revenue - g.CostOfSales;
                var netProfit = grossProfit - g.OtherExpenses;

                return new ProfitabilityLineDto(
                    g.Id, code, name, g.Revenue,
                    visibility.Cost ? g.CostOfSales : null,
                    visibility.Margin ? grossProfit : null,
                    visibility.Margin && g.Revenue != 0 ? Math.Round(grossProfit / g.Revenue * 100, 1) : null,
                    g.OtherExpenses,
                    visibility.NetProfit ? netProfit : null);
            })
            .OrderByDescending(r => r.Revenue)
            .ToList();

        return Result.Success<IReadOnlyList<ProfitabilityLineDto>>(rows);
    }

    private async Task<Dictionary<Guid, (string Code, string Name)>> ReferenceNamesAsync(ProfitabilityDimension dimension, CancellationToken cancellationToken)
    {
        return dimension switch
        {
            ProfitabilityDimension.Branch => await ToNamesAsync(dbContext.Branches, b => b.Id, b => b.Code, b => b.Name, cancellationToken),
            ProfitabilityDimension.Department => await ToNamesAsync(dbContext.Departments, d => d.Id, d => d.Code, d => d.Name, cancellationToken),
            ProfitabilityDimension.Project => await ToNamesAsync(dbContext.Projects, p => p.Id, p => p.Code, p => p.Name, cancellationToken),
            ProfitabilityDimension.CostCenter => await ToNamesAsync(dbContext.CostCenters, c => c.Id, c => c.Code, c => c.Name, cancellationToken),
            ProfitabilityDimension.ProfitCenter => await ToNamesAsync(dbContext.ProfitCenters, p => p.Id, p => p.Code, p => p.Name, cancellationToken),
            ProfitabilityDimension.BusinessUnit => await ToNamesAsync(dbContext.BusinessUnits, b => b.Id, b => b.Code, b => b.Name, cancellationToken),
            ProfitabilityDimension.SalesChannel => await ToNamesAsync(dbContext.SalesChannels, s => s.Id, s => s.Code, s => s.Name, cancellationToken),
            _ => new Dictionary<Guid, (string Code, string Name)>(),
        };
    }

    private static async Task<Dictionary<Guid, (string Code, string Name)>> ToNamesAsync<T>(
        IQueryable<T> table, Func<T, Guid> id, Func<T, string> code, Func<T, string> name, CancellationToken cancellationToken)
        where T : class
    {
        var rows = await table.AsNoTracking().ToListAsync(cancellationToken);
        return rows.ToDictionary(id, r => (code(r), name(r)));
    }
}
