using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetCashFlowStatement;

public sealed class GetCashFlowStatementQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCashFlowStatementQuery, Result<CashFlowStatementDto>>
{
    public async Task<Result<CashFlowStatementDto>> Handle(GetCashFlowStatementQuery request, CancellationToken cancellationToken)
    {
        var resolution = await PeriodToDateActivity.ResolvePeriodAsync(dbContext, request.FiscalPeriodId, cancellationToken);

        if (resolution is null)
            return Result.Failure<CashFlowStatementDto>(Error.NotFound("CashFlowStatement.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var lines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => resolution.PostedEntryIds.Contains(l.JournalEntryId) && (request.CompanyId == null || l.CompanyId == request.CompanyId))
            .Select(l => new { l.JournalEntryId, l.AccountId, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount })
            .ToListAsync(cancellationToken);

        var accountIds = lines.Select(l => l.AccountId).Distinct().ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        // Every cash-account line's net debit, cumulative since fiscal-year start through the
        // selected period -- the net change in cash for the fiscal year to date, independent of how
        // any of it gets classified into Operating/Investing/Financing below.
        var netChangeInCash = lines
            .Where(l => accountsById[l.AccountId].IsCashAccount)
            .Sum(l => l.BaseCurrencyDebitAmount - l.BaseCurrencyCreditAmount);

        // Only an entry that actually moved cash counts as a cash flow at all -- a pure accrual
        // (e.g. Dr Receivable / Cr Revenue) never touches a cash account and must not appear here.
        var cashTouchingEntryIds = lines
            .Where(l => accountsById[l.AccountId].IsCashAccount)
            .Select(l => l.JournalEntryId)
            .ToHashSet();

        // For a non-cash line inside a cash-touching entry, (Credit - Debit) is exactly that
        // account's contribution to the cash movement -- double-entry guarantees the cash-side lines
        // in the same entry net to the opposite of this, so summing this across every non-cash line
        // reproduces the total cash movement without needing to pair specific lines up.
        var contributionsByAccount = lines
            .Where(l => cashTouchingEntryIds.Contains(l.JournalEntryId) && !accountsById[l.AccountId].IsCashAccount)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Amount = g.Sum(l => l.BaseCurrencyCreditAmount - l.BaseCurrencyDebitAmount) })
            .ToList();

        List<CashFlowLineDto> Section(CashFlowCategory? category) => contributionsByAccount
            .Where(c => accountsById[c.AccountId].CashFlowCategory == category)
            .Select(c => new CashFlowLineDto(c.AccountId, accountsById[c.AccountId].Code, accountsById[c.AccountId].Name, c.Amount))
            .OrderBy(l => l.AccountCode)
            .ToList();

        var operating = Section(CashFlowCategory.Operating);
        var investing = Section(CashFlowCategory.Investing);
        var financing = Section(CashFlowCategory.Financing);
        var uncategorized = Section(null);

        // The true cash balance as of the instant before this fiscal year started -- every prior
        // fiscal year's own cash movement, computed the exact same live-derived way as everything
        // else in this handler rather than a stored opening balance (spec §5).
        var priorTotals = await PeriodToDateActivity.ComputeTotalsBeforeDateAsync(dbContext, resolution.FiscalYear.StartDate, cancellationToken, request.CompanyId);
        var priorAccountIds = priorTotals.Select(t => t.AccountId).ToList();
        var priorAccountsById = priorAccountIds.Count == 0
            ? new Dictionary<Guid, Account>()
            : await dbContext.Accounts.AsNoTracking().Where(a => priorAccountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);
        var beginningCash = priorTotals.Where(t => priorAccountsById[t.AccountId].IsCashAccount).Sum(t => t.TotalDebit - t.TotalCredit);
        var endingCash = beginningCash + netChangeInCash;

        var reportingCurrency = await DocumentCurrencies.ResolveReportingCurrencyCodeAsync(
            dbContext, request.ReportingCurrencyCode, request.CompanyId, cancellationToken);

        decimal? netChangeReporting = null, beginningReporting = null, endingReporting = null;

        if (reportingCurrency is not null)
        {
            var translated = await DocumentCurrencies.TranslateManyFromBaseAsync(dbContext, reportingCurrency, resolution.Period.EndDate, cancellationToken,
                netChangeInCash, beginningCash, endingCash);

            if (translated.IsFailure)
                return Result.Failure<CashFlowStatementDto>(translated.FirstError);

            (netChangeReporting, beginningReporting, endingReporting) = (translated.Value[0], translated.Value[1], translated.Value[2]);
        }

        var dto = new CashFlowStatementDto(
            resolution.FiscalYear.Id, resolution.FiscalYear.Name, resolution.Period.Id, resolution.Period.Name,
            operating, operating.Sum(l => l.Amount),
            investing, investing.Sum(l => l.Amount),
            financing, financing.Sum(l => l.Amount),
            uncategorized, uncategorized.Sum(l => l.Amount),
            netChangeInCash, beginningCash, endingCash,
            reportingCurrency, netChangeReporting, beginningReporting, endingReporting);

        return Result.Success(dto);
    }
}
