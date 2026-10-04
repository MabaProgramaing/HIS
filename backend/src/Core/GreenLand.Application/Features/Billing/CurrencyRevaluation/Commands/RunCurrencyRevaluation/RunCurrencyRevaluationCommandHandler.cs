using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CurrencyRevaluation.Commands.RunCurrencyRevaluation;

public sealed class RunCurrencyRevaluationCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RunCurrencyRevaluationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RunCurrencyRevaluationCommand request, CancellationToken cancellationToken)
    {
        var currencyCode = request.CurrencyCode.Trim().ToUpperInvariant();

        var account = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId, cancellationToken);

        if (account is null || !account.IsActive || !account.IsPostingAccount)
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.InvalidAccount", "The specified account does not exist, is inactive, or is not a posting account."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.NoBaseCurrency", "No base currency is configured yet."));

        if (currencyCode == baseCurrency.Code)
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.BaseCurrency", "The base currency itself has no foreign-currency exposure to revalue."));

        var gainAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.GainAccountId, cancellationToken);
        var lossAccount = await dbContext.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.LossAccountId, cancellationToken);

        if (gainAccount is null || !gainAccount.IsActive || !gainAccount.IsPostingAccount)
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.InvalidGainAccount", "The specified gain account does not exist, is inactive, or is not a posting account."));

        if (lossAccount is null || !lossAccount.IsActive || !lossAccount.IsPostingAccount)
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.InvalidLossAccount", "The specified loss account does not exist, is inactive, or is not a posting account."));

        if (request.CompanyId is { } companyId && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.InvalidCompany", "The specified company does not exist or is deactivated."));

        var alreadyRun = await dbContext.CurrencyRevaluationEntries.AsNoTracking()
            .AnyAsync(e => e.AccountId == request.AccountId && e.CurrencyCode == currencyCode && e.PeriodEndDate == request.PeriodEndDate
                && e.CompanyId == request.CompanyId, cancellationToken);

        if (alreadyRun)
            return Result.Failure<Guid>(Error.Conflict("CurrencyRevaluation.AlreadyRun", $"'{account.Code}' has already been revalued in {currencyCode} for {request.PeriodEndDate}."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null || !fiscalPeriod.CanAcceptPostings)
            return Result.Failure<Guid>(Error.Validation(
                "CurrencyRevaluation.PeriodClosed", $"Fiscal period is {(fiscalPeriod is null ? "missing" : fiscalPeriod.Status.ToString())} and cannot accept new postings."));

        // Life-to-date, not fiscal-year-to-date: a foreign-currency exposure on a Balance Sheet
        // account (the only kind this makes sense for) carries forward across fiscal years exactly
        // like PeriodToDateActivity.ComputeSinceInceptionAsync's own Asset/Liability/Equity scope.
        var periodIdsThroughSelected = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.EndDate <= fiscalPeriod.EndDate)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var relevantEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => periodIdsThroughSelected.Contains(e.FiscalPeriodId)
                && (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var foreignLines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => relevantEntryIds.Contains(l.JournalEntryId) && l.AccountId == request.AccountId && l.CurrencyCode == currencyCode
                && (request.CompanyId == null || l.CompanyId == request.CompanyId))
            .Select(l => new { l.DebitAmount, l.CreditAmount, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount })
            .ToListAsync(cancellationToken);

        // Real transactions actually entered in this currency only -- a prior revaluation always
        // posts in the base currency itself (see below), so it never shows up here and is instead
        // folded in separately via the running total of past adjustments.
        var foreignBalance = foreignLines.Sum(l => l.DebitAmount) - foreignLines.Sum(l => l.CreditAmount);
        var bookedFromRealTransactions = foreignLines.Sum(l => l.BaseCurrencyDebitAmount) - foreignLines.Sum(l => l.BaseCurrencyCreditAmount);

        var priorAdjustments = await dbContext.CurrencyRevaluationEntries.AsNoTracking()
            .Where(e => e.AccountId == request.AccountId && e.CurrencyCode == currencyCode && e.PeriodEndDate <= request.PeriodEndDate
                && (request.CompanyId == null || e.CompanyId == request.CompanyId))
            .SumAsync(e => e.AdjustmentAmount, cancellationToken);

        var currentBookedBase = bookedFromRealTransactions + priorAdjustments;

        var rate = await dbContext.ExchangeRates.AsNoTracking()
            .Where(r => r.CurrencyCode == currencyCode && r.EffectiveDate <= request.PeriodEndDate && r.RateType == ExchangeRateType.Average)
            .OrderByDescending(r => r.EffectiveDate)
            .Select(r => (decimal?)r.Rate)
            .FirstOrDefaultAsync(cancellationToken);

        if (rate is null)
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.NoExchangeRate", $"No exchange rate for '{currencyCode}' is effective on or before {request.PeriodEndDate}."));

        var rounding = await Rounding.RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        var targetBase = rounding.ToCurrency(foreignBalance * rate.Value, baseCurrency.DecimalPlaces);
        var adjustment = rounding.ToCurrency(targetBase - currentBookedBase, baseCurrency.DecimalPlaces);

        if (adjustment == 0)
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.NoAdjustmentNeeded", $"The current rate already matches '{account.Code}''s booked value in {currencyCode} -- nothing to revalue."));

        // Debit-minus-Credit convention: a positive adjustment always means Debit the account /
        // Credit the Gain account, and negative always the reverse -- correct for both a Debit-normal
        // account (an asset genuinely became more valuable) and a Credit-normal one (a liability
        // genuinely became cheaper to settle), so no branch on the account's own NormalBalance is
        // needed. Posted in the base currency itself (rate 1) since the adjustment is a paper
        // re-statement, not a real movement of foreign currency.
        var isGain = adjustment > 0;
        var amount = Math.Abs(adjustment);

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.FiscalPeriodId,
            request.PeriodEndDate,
            $"Currency revaluation of {account.Name} ({currencyCode}) for period ending {request.PeriodEndDate}",
            sourceType: "CurrencyRevaluation",
            sourceId: null);

        try
        {
            if (isGain)
            {
                journalEntry.AddLine(JournalEntryLine.Create(account.Id, amount, 0m, baseCurrency.Code, 1m, amount, 0m, companyId: request.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(gainAccount.Id, 0m, amount, baseCurrency.Code, 1m, 0m, amount, companyId: request.CompanyId));
            }
            else
            {
                journalEntry.AddLine(JournalEntryLine.Create(lossAccount.Id, amount, 0m, baseCurrency.Code, 1m, amount, 0m, companyId: request.CompanyId));
                journalEntry.AddLine(JournalEntryLine.Create(account.Id, 0m, amount, baseCurrency.Code, 1m, 0m, amount, companyId: request.CompanyId));
            }

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CurrencyRevaluation.Invalid", ex.Message));
        }

        var entry = CurrencyRevaluationEntry.Create(account.Id, currencyCode, request.PeriodEndDate, foreignBalance, rate.Value, adjustment, journalEntry.Id);
        entry.AssignCompany(request.CompanyId);

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<CurrencyRevaluationEntry>().AddAsync(entry, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(journalEntry.Id);
    }
}
