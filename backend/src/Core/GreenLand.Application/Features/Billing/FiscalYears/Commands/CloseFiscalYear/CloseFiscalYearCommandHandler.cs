using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FiscalYears.Commands.CloseFiscalYear;

public sealed class CloseFiscalYearCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CloseFiscalYearCommand, Result>
{
    public async Task<Result> Handle(CloseFiscalYearCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FiscalYear>();
        var fiscalYear = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (fiscalYear is null)
            return Result.Failure(Error.NotFound("FiscalYear.NotFound", $"Fiscal year '{request.Id}' was not found."));

        if (fiscalYear.Status != FiscalYearStatus.Open)
            return Result.Failure(Error.Validation("FiscalYear.InvalidTransition", $"Cannot close a fiscal year in {fiscalYear.Status} status."));

        var retainedEarningsAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.RetainedEarningsAccountId, cancellationToken);

        if (retainedEarningsAccount is null || !retainedEarningsAccount.IsPostingAccount || !retainedEarningsAccount.IsActive)
            return Result.Failure(Error.Validation(
                "FiscalYear.InvalidRetainedEarningsAccount",
                $"Retained Earnings account must be an active posting account (was {(retainedEarningsAccount is null ? "not found" : retainedEarningsAccount.Code)})."));

        var lastPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.FiscalYearId == request.Id)
            .OrderByDescending(p => p.EndDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (lastPeriod is null)
            return Result.Failure(Error.Validation("FiscalYear.NoPeriods", $"Fiscal year '{fiscalYear.Code}' has no fiscal periods to close."));

        if (!lastPeriod.CanAcceptPostings)
            return Result.Failure(Error.Validation(
                "FiscalYear.LastPeriodClosed", $"The fiscal year's last period ('{lastPeriod.Name}') is {lastPeriod.Status} and can no longer accept the closing entry."));

        var activity = await PeriodToDateActivity.ComputeAsync(dbContext, lastPeriod.Id, cancellationToken);

        // ComputeAsync only returns null when the period itself isn't found, which lastPeriod already proves it is.
        var accountIds = activity!.Totals.Select(t => t.AccountId).ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);

        var revenueLines = activity.Totals
            .Where(t => accountsById[t.AccountId].Type == AccountType.Revenue)
            .Select(t => (AccountId: t.AccountId, Balance: t.TotalCredit - t.TotalDebit))
            .Where(t => t.Balance != 0)
            .ToList();

        var expenseLines = activity.Totals
            .Where(t => accountsById[t.AccountId].Type == AccountType.Expense)
            .Select(t => (AccountId: t.AccountId, Balance: t.TotalDebit - t.TotalCredit))
            .Where(t => t.Balance != 0)
            .ToList();

        var totalRevenue = revenueLines.Sum(t => t.Balance);
        var totalExpenses = expenseLines.Sum(t => t.Balance);
        var netIncome = totalRevenue - totalExpenses;

        if (revenueLines.Count > 0 || expenseLines.Count > 0)
        {
            var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

            if (baseCurrency is null)
                return Result.Failure(Error.Validation("FiscalYear.NoBaseCurrency", "No base currency is configured yet."));

            var closingEntry = JournalEntry.Create(
                id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
                lastPeriod.Id,
                request.ClosingEntryDate,
                $"Year-end closing for {fiscalYear.Name}",
                sourceType: "FiscalYearClosing",
                sourceId: fiscalYear.Id);

            foreach (var (accountId, balance) in revenueLines)
                closingEntry.AddLine(JournalEntryLine.Create(accountId, balance, 0m, baseCurrency.Code, 1m, balance, 0m));

            foreach (var (accountId, balance) in expenseLines)
                closingEntry.AddLine(JournalEntryLine.Create(accountId, 0m, balance, baseCurrency.Code, 1m, 0m, balance));

            if (netIncome > 0)
                closingEntry.AddLine(JournalEntryLine.Create(request.RetainedEarningsAccountId, 0m, netIncome, baseCurrency.Code, 1m, 0m, netIncome));
            else if (netIncome < 0)
                closingEntry.AddLine(JournalEntryLine.Create(request.RetainedEarningsAccountId, -netIncome, 0m, baseCurrency.Code, 1m, -netIncome, 0m));

            try
            {
                closingEntry.SubmitForApproval();
                closingEntry.Approve();
                closingEntry.Post(dateTimeProvider.UtcNow);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure(Error.Validation("FiscalYear.InvalidClosingEntry", ex.Message));
            }

            await unitOfWork.Repository<JournalEntry>().AddAsync(closingEntry, cancellationToken);
        }

        try
        {
            fiscalYear.Close();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("FiscalYear.InvalidTransition", ex.Message));
        }

        repository.Update(fiscalYear);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
