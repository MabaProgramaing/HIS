namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// The currency a document is transacted in and the rate it was converted at (spec §44): how many units of the base
/// currency one unit of <see cref="Code"/> was worth, on which date, from which source. Captured once when the document
/// is drafted and kept, so posting, payments and notes all convert at the rate the document was issued at -- the
/// difference against a later settlement rate is a realized exchange gain or loss (spec §46), never a silent restatement.
/// A document in the base currency has rate 1 and no <see cref="Source"/>: nothing was looked up.
/// </summary>
public sealed record DocumentCurrency(string Code, decimal Rate, DateOnly RateDate, ExchangeRateSource? Source)
{
    public bool IsBaseCurrency => Source is null;

    public static DocumentCurrency Base(string code, DateOnly date) => new(code, 1m, date, null);

    public DocumentCurrency Validated()
    {
        if (string.IsNullOrWhiteSpace(Code) || Code.Trim().Length != 3)
            throw new ArgumentException("Currency code must be a 3-letter ISO 4217 code.", nameof(Code));

        if (Rate <= 0)
            throw new ArgumentOutOfRangeException(nameof(Rate), "Exchange rate must be greater than zero.");

        if (Source is null && Rate != 1m)
            throw new ArgumentException("A base-currency document converts at exactly 1.", nameof(Rate));

        return this with { Code = Code.Trim().ToUpperInvariant() };
    }
}
