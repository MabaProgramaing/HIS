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

        // Closed per company and trading partner, with each company's result going to its own retained earnings: one
        // closing line per account would net companies against each other and leave every company's own profit and
        // loss open, and closing intercompany trading without its partner would stop consolidation eliminating it.
        var activity = await PeriodToDateActivity.ComputeByCompanyAsync(dbContext, lastPeriod.Id, cancellationToken);

        // ComputeByCompanyAsync only returns null when the period itself isn't found, which lastPeriod already proves it is.
        var accountIds = activity!.Select(t => t.AccountId).Distinct().ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);

        // Signed as revenue: credit-minus-debit, so an expense account's balance comes out negative.
        var profitAndLoss = activity
            .Where(t => accountsById[t.AccountId].Type is AccountType.Revenue or AccountType.Expense)
            .Select(t => (t.AccountId, t.CompanyId, t.PartnerId, Balance: t.TotalCredit - t.TotalDebit))
            .Where(t => t.Balance != 0)
            .ToList();

        if (profitAndLoss.Count > 0)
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

            var currency = baseCurrency.Code;

            try
            {
                foreach (var (accountId, companyId, partnerId, balance) in profitAndLoss)
                {
                    closingEntry.AddLine(balance > 0
                        ? JournalEntryLine.Create(accountId, balance, 0m, currency, 1m, balance, 0m, companyId: companyId, intercompanyPartnerId: partnerId)
                        : JournalEntryLine.Create(accountId, 0m, -balance, currency, 1m, 0m, -balance, companyId: companyId, intercompanyPartnerId: partnerId));
                }

                foreach (var group in profitAndLoss.GroupBy(t => (t.CompanyId, t.PartnerId)))
                {
                    var netIncome = group.Sum(t => t.Balance);

                    if (netIncome > 0)
                        closingEntry.AddLine(JournalEntryLine.Create(
                            request.RetainedEarningsAccountId, 0m, netIncome, currency, 1m, 0m, netIncome, companyId: group.Key.CompanyId, intercompanyPartnerId: group.Key.PartnerId));
                    else if (netIncome < 0)
                        closingEntry.AddLine(JournalEntryLine.Create(
                            request.RetainedEarningsAccountId, -netIncome, 0m, currency, 1m, -netIncome, 0m, companyId: group.Key.CompanyId, intercompanyPartnerId: group.Key.PartnerId));
                }
            }
            catch (ArgumentException ex)
            {
                return Result.Failure(Error.Validation("FiscalYear.InvalidClosingEntry", ex.Message));
            }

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
