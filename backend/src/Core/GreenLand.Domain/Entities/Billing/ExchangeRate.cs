using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>How many units of the base currency one unit of <see cref="CurrencyCode"/> is worth,
/// effective from a given date (spec §45) -- <see cref="JournalEntryLine"/>'s base-currency amounts
/// for a non-base-currency line are computed from whichever rate is effective on/before the entry's
/// date. Rates are never edited or deleted once recorded, matching spec §157 (no silent financial
/// mutation) -- a corrected rate is a new row with a later effective date, not an edit of this one.</summary>
public sealed class ExchangeRate : AuditableEntity
{
    public string CurrencyCode { get; private set; } = null!;

    public decimal Rate { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    public ExchangeRateSource Source { get; private set; }

    public ExchangeRateType RateType { get; private set; } = ExchangeRateType.Average;

    private ExchangeRate()
    {
    }

    public static ExchangeRate Create(
        string currencyCode, decimal rate, DateOnly effectiveDate, ExchangeRateSource source, ExchangeRateType rateType = ExchangeRateType.Average)
    {
        if (!Enum.IsDefined(rateType))
            throw new ArgumentException("Rate type must be a recognized value.", nameof(rateType));

        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new ArgumentException("Currency code must be a 3-letter ISO 4217 code.", nameof(currencyCode));

        if (rate <= 0)
            throw new ArgumentOutOfRangeException(nameof(rate), "Exchange rate must be greater than zero.");

        return new ExchangeRate
        {
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            Rate = rate,
            EffectiveDate = effectiveDate,
            Source = source,
            RateType = rateType,
        };
    }
}
