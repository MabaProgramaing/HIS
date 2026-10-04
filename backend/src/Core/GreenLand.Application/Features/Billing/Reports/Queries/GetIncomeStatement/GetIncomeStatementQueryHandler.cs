using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Security;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetIncomeStatement;

/// <summary>Net income is withheld (null) from a caller without View Net Profit (spec §61).</summary>
public sealed class GetIncomeStatementQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetIncomeStatementQuery, Result<IncomeStatementDto>>
{
    public async Task<Result<IncomeStatementDto>> Handle(GetIncomeStatementQuery request, CancellationToken cancellationToken)
    {
        var activity = await PeriodToDateActivity.ComputeAsync(dbContext, request.FiscalPeriodId, cancellationToken, request.CompanyId);

        if (activity is null)
            return Result.Failure<IncomeStatementDto>(Error.NotFound("IncomeStatement.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var accountIds = activity.Totals.Select(t => t.AccountId).ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var revenue = BuildSection(activity.Totals, accountsById, AccountType.Revenue, creditNormal: true);
        var expenses = BuildSection(activity.Totals, accountsById, AccountType.Expense, creditNormal: false);

        var totalRevenue = revenue.Sum(l => l.Amount);
        var totalExpenses = expenses.Sum(l => l.Amount);
        var netIncome = currentUser.HasPermission(SensitiveFinancialPermissions.ViewNetProfit) ? totalRevenue - totalExpenses : (decimal?)null;

        var reportingCurrency = await DocumentCurrencies.ResolveReportingCurrencyCodeAsync(
            dbContext, request.ReportingCurrencyCode, request.CompanyId, cancellationToken);

        decimal? revenueReporting = null, expensesReporting = null, netIncomeReporting = null;

        if (reportingCurrency is not null)
        {
            var translated = await DocumentCurrencies.TranslateManyFromBaseAsync(dbContext, reportingCurrency, activity.Period.EndDate, cancellationToken,
                totalRevenue, totalExpenses);

            if (translated.IsFailure)
                return Result.Failure<IncomeStatementDto>(translated.FirstError);

            (revenueReporting, expensesReporting) = (translated.Value[0], translated.Value[1]);
            netIncomeReporting = netIncome is not null ? revenueReporting - expensesReporting : null;
        }

        var dto = new IncomeStatementDto(
            activity.FiscalYear.Id, activity.FiscalYear.Name, activity.Period.Id, activity.Period.Name,
            revenue, totalRevenue, expenses, totalExpenses, netIncome,
            reportingCurrency, revenueReporting, expensesReporting, netIncomeReporting);

        return Result.Success(dto);
    }

    /// <summary>Mirrors <c>GetBalanceSheetQueryHandler.BuildSection</c>'s sign convention: Revenue
    /// (credit-normal) as credit-minus-debit, Expenses (debit-normal) as debit-minus-credit, so
    /// ordinary activity of either kind reads as a positive number.</summary>
    private static List<IncomeStatementLineDto> BuildSection(
        IReadOnlyList<PeriodToDateActivity.AccountTotals> totals, IReadOnlyDictionary<Guid, Account> accountsById, AccountType type, bool creditNormal)
    {
        return totals
            .Where(t => accountsById[t.AccountId].Type == type)
            .Select(t =>
            {
                var account = accountsById[t.AccountId];
                var amount = creditNormal ? t.TotalCredit - t.TotalDebit : t.TotalDebit - t.TotalCredit;
                return new IncomeStatementLineDto(account.Id, account.Code, account.Name, amount);
            })
            .OrderBy(l => l.AccountCode)
            .ToList();
    }
}
