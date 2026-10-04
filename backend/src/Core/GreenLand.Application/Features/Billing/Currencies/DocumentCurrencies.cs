using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Currencies;

/// <summary>A document's currency together with how to bring its amounts into the base currency (spec §44-45).</summary>
public sealed class DocumentCurrencyContext(DocumentCurrency currency, Currency baseCurrency, RoundingRules rounding)
{
    public DocumentCurrency Currency { get; } = currency;

    public Currency BaseCurrency { get; } = baseCurrency;

    public RoundingRules Rounding { get; } = rounding;

    /// <summary>Base-currency amounts are rounded to the base currency's own precision (spec §94).</summary>
    public RoundingRule BaseRounding { get; } = new(baseCurrency.DecimalPlaces, rounding.CurrencyMethod);

    /// <summary>An amount already in base-currency units, rounded to the base precision. Identity for a base-currency
    /// document, whose figures stay exactly as priced so nothing changes for single-currency books.</summary>
    public decimal RoundBase(decimal baseValue) => Currency.IsBaseCurrency ? baseValue : BaseRounding.Round(baseValue);

    /// <summary>An amount in the document's currency converted at the document's rate.</summary>
    public decimal ToBase(decimal amount) => RoundBase(amount * Currency.Rate);
}

/// <summary>
/// Picks the currency and rate a document is drafted or settled in (spec §44-45): the requested currency, else the
/// party's default, else the base currency; the rate is the one given by hand (source Manual) or else the latest
/// recorded rate effective on or before the document date -- the same as-of lookup journal entries use.
/// </summary>
public static class DocumentCurrencies
{
    /// <param name="rateType">Which published rate to convert at (receivables buying, payables selling); the average rate
    /// is used when that one is not recorded for the currency.</param>
    public static async Task<Result<DocumentCurrencyContext>> ResolveAsync(
        IApplicationDbContext dbContext, string? currencyCode, decimal? manualRate, DateOnly date, CancellationToken cancellationToken,
        ExchangeRateType rateType = ExchangeRateType.Average)
    {
        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Fail("DocumentCurrency.NoBaseCurrency", "No base currency is configured yet.");

        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        var code = string.IsNullOrWhiteSpace(currencyCode) ? baseCurrency.Code : currencyCode.Trim().ToUpperInvariant();

        if (code == baseCurrency.Code)
        {
            if (manualRate is not null && manualRate != 1m)
                return Fail("DocumentCurrency.BaseCurrencyRate", $"{code} is the base currency -- it converts at exactly 1.");

            return Result.Success(new DocumentCurrencyContext(DocumentCurrency.Base(code, date), baseCurrency, rounding));
        }

        var isActive = await dbContext.Currencies.AsNoTracking().AnyAsync(c => c.Code == code && c.IsActive, cancellationToken);

        if (!isActive)
            return Fail("DocumentCurrency.InvalidCurrency", $"Currency '{code}' does not exist or is deactivated.");

        if (manualRate is { } rate)
        {
            if (rate <= 0)
                return Fail("DocumentCurrency.InvalidRate", "An exchange rate must be greater than zero.");

            var manual = new DocumentCurrency(code, rounding.ExchangeRate.Round(rate), date, ExchangeRateSource.Manual);
            return Result.Success(new DocumentCurrencyContext(manual, baseCurrency, rounding));
        }

        var recorded = await LatestRateAsync(dbContext, code, date, rateType, cancellationToken);

        if (recorded is null)
            return Fail("DocumentCurrency.NoExchangeRate", $"No exchange rate for '{code}' is effective on or before {date} -- record one or enter the rate by hand.");

        var looked = new DocumentCurrency(code, recorded.Rate, recorded.EffectiveDate, recorded.Source);
        return Result.Success(new DocumentCurrencyContext(looked, baseCurrency, rounding));
    }

    /// <summary>The currency a new draft is written in. With no base currency configured yet and none asked for, the
    /// draft carries no currency -- as every draft did before multi-currency -- and posting it waits for one.</summary>
    public static async Task<Result<DocumentCurrency?>> ForDraftAsync(
        IApplicationDbContext dbContext, string? currencyCode, decimal? manualRate, DateOnly date, CancellationToken cancellationToken,
        ExchangeRateType rateType = ExchangeRateType.Average)
    {
        if (string.IsNullOrWhiteSpace(currencyCode) && manualRate is null
            && !await dbContext.Currencies.AsNoTracking().AnyAsync(c => c.IsBaseCurrency, cancellationToken))
        {
            return Result.Success<DocumentCurrency?>(null);
        }

        var resolved = await ResolveAsync(dbContext, currencyCode, manualRate, date, cancellationToken, rateType);
        return resolved.IsSuccess ? Result.Success<DocumentCurrency?>(resolved.Value.Currency) : Result.Failure<DocumentCurrency?>(resolved.FirstError);
    }

    /// <summary>The context of a document that already carries its currency and rate -- no lookup, the stored rate is
    /// what it was issued at. A document from before multi-currency (no currency recorded) is in the base currency.</summary>
    public static async Task<Result<DocumentCurrencyContext>> ForDocumentAsync(
        IApplicationDbContext dbContext, string? currencyCode, decimal rate, DateOnly? rateDate, ExchangeRateSource? source, DateOnly documentDate,
        CancellationToken cancellationToken)
    {
        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return Fail("DocumentCurrency.NoBaseCurrency", "No base currency is configured yet.");

        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        var currency = source is null
            ? DocumentCurrency.Base(currencyCode ?? baseCurrency.Code, rateDate ?? documentDate)
            : new DocumentCurrency(currencyCode!, rate, rateDate ?? documentDate, source);

        return Result.Success(new DocumentCurrencyContext(currency, baseCurrency, rounding));
    }

    /// <summary>The latest recorded rate of <paramref name="rateType"/> effective on or before <paramref name="date"/>; the
    /// latest average rate when none of that type is recorded.</summary>
    public static async Task<ExchangeRate?> LatestRateAsync(
        IApplicationDbContext dbContext, string currencyCode, DateOnly date, ExchangeRateType rateType, CancellationToken cancellationToken)
    {
        ExchangeRate? Latest(IEnumerable<ExchangeRate> rates, ExchangeRateType type) =>
            rates.Where(r => r.RateType == type).OrderByDescending(r => r.EffectiveDate).FirstOrDefault();

        var candidates = await dbContext.ExchangeRates.AsNoTracking()
            .Where(r => r.CurrencyCode == currencyCode && r.EffectiveDate <= date
                && (r.RateType == rateType || r.RateType == ExchangeRateType.Average))
            .ToListAsync(cancellationToken);

        return Latest(candidates, rateType) ?? Latest(candidates, ExchangeRateType.Average);
    }

    /// <summary>The reporting currency a financial statement translates into (spec §44): the one explicitly asked
    /// for, else the filtered company's own configured one, else none -- unchanged from base-currency-only.</summary>
    public static async Task<string?> ResolveReportingCurrencyCodeAsync(
        IApplicationDbContext dbContext, string? explicitCode, Guid? companyId, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(explicitCode))
            return explicitCode.Trim().ToUpperInvariant();

        if (companyId is not { } company)
            return null;

        return await dbContext.Companies.AsNoTracking()
            .Where(c => c.Id == company)
            .Select(c => c.ReportingCurrencyCode)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Translates a base-currency figure into a reporting currency at the latest average rate effective on or
    /// before <paramref name="date"/> (spec §44 Reporting Currency) -- identity when the reporting currency *is* the
    /// base currency. Used to show a financial statement's own totals in a second currency alongside the base-currency
    /// figures that remain the ledger of record; never posted, purely presentational.</summary>
    public static async Task<Result<decimal>> TranslateFromBaseAsync(
        IApplicationDbContext dbContext, decimal baseAmount, string reportingCurrencyCode, DateOnly date, CancellationToken cancellationToken)
    {
        var baseCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

        if (baseCurrency is null)
            return FailDecimal("DocumentCurrency.NoBaseCurrency", "No base currency is configured yet.");

        var code = reportingCurrencyCode.Trim().ToUpperInvariant();

        if (code == baseCurrency.Code)
            return Result.Success(baseAmount);

        var reportingCurrency = await dbContext.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.Code == code && c.IsActive, cancellationToken);

        if (reportingCurrency is null)
            return FailDecimal("DocumentCurrency.InvalidCurrency", $"Currency '{code}' does not exist or is deactivated.");

        var rate = await LatestRateAsync(dbContext, code, date, ExchangeRateType.Average, cancellationToken);

        if (rate is null)
            return FailDecimal("DocumentCurrency.NoExchangeRate", $"No exchange rate for '{code}' is effective on or before {date}.");

        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        return Result.Success(rounding.ToCurrency(baseAmount / rate.Rate, reportingCurrency.DecimalPlaces));
    }

    /// <summary>Translates several base-currency totals into one reporting currency in one rate lookup (spec §44) --
    /// what a financial statement's own handful of headline totals need, in the order given.</summary>
    public static async Task<Result<decimal[]>> TranslateManyFromBaseAsync(
        IApplicationDbContext dbContext, string reportingCurrencyCode, DateOnly date, CancellationToken cancellationToken, params decimal[] baseAmounts)
    {
        var results = new decimal[baseAmounts.Length];

        for (var i = 0; i < baseAmounts.Length; i++)
        {
            var translated = await TranslateFromBaseAsync(dbContext, baseAmounts[i], reportingCurrencyCode, date, cancellationToken);

            if (translated.IsFailure)
                return Result.Failure<decimal[]>(translated.FirstError);

            results[i] = translated.Value;
        }

        return Result.Success(results);
    }

    /// <summary>The account pair a realized exchange difference posts to (spec §46), from the configured posting rule:
    /// Debit = exchange loss, Credit = exchange gain.</summary>
    public static async Task<Result<(Guid LossAccountId, Guid GainAccountId)>> ExchangeDifferenceAccountsAsync(
        IApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var rule = await dbContext.PostingRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Event == PostingRuleEvents.ExchangeDifferenceRealized && r.IsActive, cancellationToken);

        if (rule?.DebitAccountId is not { } loss || rule.CreditAccountId is not { } gain)
        {
            return Result.Failure<(Guid, Guid)>(Error.Validation(
                "DocumentCurrency.NoExchangeDifferenceAccounts",
                $"This settlement realizes an exchange gain or loss, but no active '{PostingRuleEvents.ExchangeDifferenceRealized}' posting rule configures both the loss (debit) and gain (credit) accounts."));
        }

        return Result.Success((loss, gain));
    }

    /// <summary>Posts a realized exchange difference in the base currency: a gain (positive) credited to the gain
    /// account, a loss debited to the loss account.</summary>
    public static void AddExchangeDifference(
        JournalEntry journalEntry, decimal gain, (Guid LossAccountId, Guid GainAccountId) accounts, string baseCurrencyCode, Guid? companyId = null,
        Guid? branchId = null)
    {
        if (gain > 0)
            journalEntry.AddLine(JournalEntryLine.Create(accounts.GainAccountId, 0m, gain, baseCurrencyCode, 1m, 0m, gain, "Realized exchange gain", companyId: companyId, branchId: branchId));
        else if (gain < 0)
            journalEntry.AddLine(JournalEntryLine.Create(accounts.LossAccountId, -gain, 0m, baseCurrencyCode, 1m, -gain, 0m, "Realized exchange loss", companyId: companyId, branchId: branchId));
    }

    private static Result<DocumentCurrencyContext> Fail(string code, string message) =>
        Result.Failure<DocumentCurrencyContext>(Error.Validation(code, message));

    private static Result<decimal> FailDecimal(string code, string message) =>
        Result.Failure<decimal>(Error.Validation(code, message));
}
