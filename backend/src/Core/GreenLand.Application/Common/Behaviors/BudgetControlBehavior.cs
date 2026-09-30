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
/// everywhere a spec lists more modes/scopes than are actually modeled. Only budgets that count are summed:
/// a revision replaces the budget it revises and a forecast never controls (see <c>BudgetVersioning</c>). Scoped to whichever
/// commands implement <see cref="IBudgetControlledCommand"/> -- currently just
/// <c>PostJournalEntryCommand</c>. Document postings that build their own entry call
/// <see cref="BudgetControlCheck"/> directly (purchase invoices and outgoing cheques do). Deliberately only
/// the decisions that commit money: recording what has already happened (a bank withdrawal, an accrual, petty cash
/// replenishment) is not gated, because refusing to record it would not stop the spending, only make the books wrong.</summary>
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

        var violation = await BudgetControlCheck.FindFirstViolationAsync(dbContext, journalEntry, cancellationToken);

        return violation is not null ? ResultFactory.CreateFailure<TResponse>(violation) : await next(cancellationToken);
    }
}
