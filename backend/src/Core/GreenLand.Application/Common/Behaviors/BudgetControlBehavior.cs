using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>Budget Control (spec §54): blocks a Journal Entry Post when it would push any budgeted
/// account/cost-center combination past its budgeted-to-date amount for the fiscal year (summed
/// across every <see cref="Budget"/> that has a line for that combination -- <see cref="Budget"/>'s
/// own <c>Code</c> is unique, not <c>FiscalYearId</c>, so more than one named budget can target the
/// same year). Only combinations that have at least one <see cref="BudgetLine"/> defined are
/// controlled -- an unbudgeted account posts freely, the same "absence of a rule means no
/// constraint" precedent Customer Credit Limit Enforcement already follows (only checked when a
/// limit is actually set). Blocking only, not warning or requiring-approval (the other two modes
/// spec §54 lists) -- the simplest real version, the same deliberate narrowing this codebase applies
/// everywhere a spec lists more modes/scopes than are actually modeled (e.g. <see cref="Budget"/>
/// itself only ever creates the <see cref="BudgetVersion.Original"/> version). Scoped to whichever
/// commands implement <see cref="IBudgetControlledCommand"/> -- currently just
/// <c>PostJournalEntryCommand</c>, not every other auto-posting command (Deposits, Payments,
/// Cheques, ...) this codebase has.</summary>
public sealed class BudgetControlBehavior<TRequest, TResponse>(IApplicationDbContext dbContext)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not IBudgetControlledCommand budgetControlled)
            return await next(cancellationToken);

        var journalEntry = await dbContext.JournalEntries.AsNoTracking()
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == budgetControlled.JournalEntryId, cancellationToken);

        // An entry Budget Control can't find, or whose period can't be resolved, is the handler's
        // own NotFound/PeriodClosed check to make -- nothing for Budget Control to compare against.
        if (journalEntry is null)
            return await next(cancellationToken);

        var violation = await FindFirstViolationAsync(journalEntry, cancellationToken);

        return violation is not null ? ResultFactory.CreateFailure<TResponse>(violation) : await next(cancellationToken);
    }

    private async Task<Error?> FindFirstViolationAsync(JournalEntry journalEntry, CancellationToken cancellationToken)
    {
        var resolution = await PeriodToDateActivity.ResolvePeriodAsync(dbContext, journalEntry.FiscalPeriodId, cancellationToken);

        if (resolution is null)
            return null;

        var periodIdsInYearToDate = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.FiscalYearId == resolution.FiscalYear.Id && p.EndDate <= resolution.Period.EndDate)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var touchedAccountIds = journalEntry.Lines.Select(l => l.AccountId).Distinct().ToList();

        var budgetedByKey = (await dbContext.BudgetLines.AsNoTracking()
                .Where(l => touchedAccountIds.Contains(l.AccountId) && periodIdsInYearToDate.Contains(l.FiscalPeriodId))
                .ToListAsync(cancellationToken))
            .GroupBy(l => (l.AccountId, l.CostCenterId))
            .ToDictionary(g => g.Key, g => g.Sum(l => l.BudgetedAmount));

        // Nothing this entry touches is budgeted at all -- the common case, and cheapest to bail
        // out of before running the two heavier queries below.
        if (budgetedByKey.Count == 0)
            return null;

        var actualByKey = (await dbContext.JournalEntryLines.AsNoTracking()
                .Where(l => touchedAccountIds.Contains(l.AccountId) && resolution.PostedEntryIds.Contains(l.JournalEntryId))
                .Select(l => new { l.AccountId, l.CostCenterId, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount })
                .ToListAsync(cancellationToken))
            .GroupBy(l => (l.AccountId, l.CostCenterId))
            .ToDictionary(g => g.Key, g => (Debit: g.Sum(l => l.BaseCurrencyDebitAmount), Credit: g.Sum(l => l.BaseCurrencyCreditAmount)));

        var thisEntryByKey = journalEntry.Lines
            .GroupBy(l => (l.AccountId, l.CostCenterId))
            .ToDictionary(g => g.Key, g => (Debit: g.Sum(l => l.BaseCurrencyDebitAmount), Credit: g.Sum(l => l.BaseCurrencyCreditAmount)));

        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => touchedAccountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        foreach (var (key, budgetedAmount) in budgetedByKey)
        {
            var account = accountsById[key.AccountId];
            var actual = actualByKey.GetValueOrDefault(key);
            var thisEntry = thisEntryByKey.GetValueOrDefault(key);

            var projectedActual = account.NormalBalance == NormalBalance.Debit
                ? actual.Debit + thisEntry.Debit - actual.Credit - thisEntry.Credit
                : actual.Credit + thisEntry.Credit - actual.Debit - thisEntry.Debit;

            if (projectedActual > budgetedAmount)
            {
                return Error.Validation(
                    "JournalEntry.BudgetExceeded",
                    $"Posting this entry would bring {account.Code}'s fiscal-year-to-date activity to {projectedActual:0.####}, " +
                    $"exceeding its budgeted {budgetedAmount:0.####}.");
            }
        }

        return null;
    }
}
