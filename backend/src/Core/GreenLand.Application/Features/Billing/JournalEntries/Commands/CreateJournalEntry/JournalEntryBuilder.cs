using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;

/// <summary>
/// Validates a set of lines against the chart of accounts, currencies and dimensions, converts each to
/// the base currency, and returns a balanced-shape Draft <see cref="JournalEntry"/> that has not been
/// persisted. Shared by the user-facing <see cref="CreateJournalEntryCommand"/> and by system-initiated
/// postings, so a journal entry is built by exactly one set of rules whoever asks for it.
/// </summary>
internal static class JournalEntryBuilder
{
    public static async Task<Result<JournalEntry>> BuildAsync(
        IApplicationDbContext dbContext,
        IDateTimeProvider dateTimeProvider,
        Guid fiscalPeriodId,
        DateOnly entryDate,
        string? description,
        IReadOnlyList<CreateJournalEntryLineInput> lines,
        string? sourceType,
        Guid? sourceId,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.NoLines", "A journal entry must have at least one line."));

        var fiscalPeriodExists = await dbContext.FiscalPeriods.AsNoTracking()
            .AnyAsync(p => p.Id == fiscalPeriodId, cancellationToken);

        if (!fiscalPeriodExists)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidFiscalPeriod", "The specified fiscal period does not exist."));

        var accountIds = lines.Select(l => l.AccountId).Distinct().ToList();

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.IsActive, a.IsPostingAccount, a.Code })
            .ToListAsync(cancellationToken);

        if (accounts.Count != accountIds.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidAccount", "One or more specified accounts do not exist."));

        var nonPostingAccount = accounts.FirstOrDefault(a => !a.IsPostingAccount);

        if (nonPostingAccount is not null)
            return Result.Failure<JournalEntry>(Error.Validation(
                "JournalEntry.NotPostingAccount", $"Account '{nonPostingAccount.Code}' is a header account and cannot receive postings."));

        var inactiveAccount = accounts.FirstOrDefault(a => !a.IsActive);

        if (inactiveAccount is not null)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InactiveAccount", $"Account '{inactiveAccount.Code}' is deactivated."));

        var currencyCodes = lines.Select(l => l.CurrencyCode.Trim().ToUpperInvariant()).Distinct().ToList();

        var currencies = await dbContext.Currencies.AsNoTracking()
            .Where(c => currencyCodes.Contains(c.Code))
            .ToDictionaryAsync(c => c.Code, cancellationToken);

        if (currencies.Count != currencyCodes.Count)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidCurrency", "One or more specified currencies do not exist."));

        var baseCurrency = await dbContext.Currencies.AsNoTracking()
            .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.NoBaseCurrency", "No base currency is configured yet."));

        // For each non-base currency in use, the rate effective on/before the entry date (spec §45
        // "as-of" lookup, matching how a period-end revaluation or a back-dated entry needs the rate
        // that was actually in force then, not today's).
        var nonBaseCurrencyCodes = currencyCodes.Where(code => code != baseCurrency.Code).ToList();
        var ratesByCurrency = new Dictionary<string, decimal>();

        foreach (var currencyCode in nonBaseCurrencyCodes)
        {
            var rate = await dbContext.ExchangeRates.AsNoTracking()
                .Where(r => r.CurrencyCode == currencyCode && r.EffectiveDate <= entryDate)
                .OrderByDescending(r => r.EffectiveDate)
                .Select(r => (decimal?)r.Rate)
                .FirstOrDefaultAsync(cancellationToken);

            if (rate is null)
                return Result.Failure<JournalEntry>(Error.Validation(
                    "JournalEntry.NoExchangeRate", $"No exchange rate for '{currencyCode}' is effective on or before {entryDate}."));

            ratesByCurrency[currencyCode] = rate.Value;
        }

        var costCenterIds = lines.Where(l => l.CostCenterId is not null).Select(l => l.CostCenterId!.Value).Distinct().ToList();

        if (costCenterIds.Count > 0)
        {
            var existingCostCenterCount = await dbContext.BillingCostCenters.AsNoTracking()
                .CountAsync(c => costCenterIds.Contains(c.Id), cancellationToken);

            if (existingCostCenterCount != costCenterIds.Count)
                return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidCostCenter", "One or more specified cost centers do not exist."));
        }

        var profitCenterIds = lines.Where(l => l.ProfitCenterId is not null).Select(l => l.ProfitCenterId!.Value).Distinct().ToList();

        if (profitCenterIds.Count > 0)
        {
            var existingProfitCenterCount = await dbContext.ProfitCenters.AsNoTracking()
                .CountAsync(p => profitCenterIds.Contains(p.Id), cancellationToken);

            if (existingProfitCenterCount != profitCenterIds.Count)
                return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidProfitCenter", "One or more specified profit centers do not exist."));
        }

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            fiscalPeriodId,
            entryDate,
            description,
            sourceType,
            sourceId);

        foreach (var line in lines)
        {
            var currencyCode = line.CurrencyCode.Trim().ToUpperInvariant();
            var exchangeRate = currencyCode == baseCurrency.Code ? 1m : ratesByCurrency[currencyCode];

            // No configurable Rounding Engine exists yet (spec §94) -- rounds to the base currency's
            // own decimal places, away from zero, which is correct for the base-currency case
            // (rate=1, no rounding actually occurs) and a reasonable default for converted amounts.
            var baseDebit = Math.Round(line.DebitAmount * exchangeRate, baseCurrency.DecimalPlaces, MidpointRounding.AwayFromZero);
            var baseCredit = Math.Round(line.CreditAmount * exchangeRate, baseCurrency.DecimalPlaces, MidpointRounding.AwayFromZero);

            try
            {
                journalEntry.AddLine(JournalEntryLine.Create(
                    line.AccountId,
                    line.DebitAmount,
                    line.CreditAmount,
                    currencyCode,
                    exchangeRate,
                    baseCurrencyDebitAmount: baseDebit,
                    baseCurrencyCreditAmount: baseCredit,
                    line.Description,
                    line.CostCenterId,
                    line.ProfitCenterId));
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<JournalEntry>(Error.Validation("JournalEntry.InvalidLine", ex.Message));
            }
        }

        return Result.Success(journalEntry);
    }
}
