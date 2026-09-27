using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>How a value is brought to a rule's number of decimals (spec §94).</summary>
public enum RoundingMethod
{
    /// <summary>Half to even ("banker's rounding"): .5 goes to the even neighbour, so rounding errors do not
    /// drift one way over many lines. What pricing always did implicitly (<c>Math.Round</c>'s default).</summary>
    HalfEven = 1,

    /// <summary>Half away from zero: .5 always goes up in size -- the commercial convention most tax authorities use.</summary>
    HalfAwayFromZero = 2,

    /// <summary>Truncate: anything past the last decimal is dropped.</summary>
    TowardZero = 3,

    /// <summary>Any remainder past the last decimal rounds up in size.</summary>
    AwayFromZero = 4,
}

/// <summary>One rounding step: to <see cref="Decimals"/> places by <see cref="Method"/>.</summary>
public sealed record RoundingRule(int Decimals, RoundingMethod Method)
{
    public decimal Round(decimal value) => Method switch
    {
        RoundingMethod.HalfEven => Math.Round(value, Decimals, MidpointRounding.ToEven),
        RoundingMethod.HalfAwayFromZero => Math.Round(value, Decimals, MidpointRounding.AwayFromZero),
        RoundingMethod.TowardZero => Math.Round(value, Decimals, MidpointRounding.ToZero),
        RoundingMethod.AwayFromZero => Math.Round(value, Decimals, value >= 0 ? MidpointRounding.ToPositiveInfinity : MidpointRounding.ToNegativeInfinity),
        _ => throw new InvalidOperationException($"Unknown rounding method {Method}."),
    };
}

/// <summary>
/// Every place a financial figure is rounded, as one value (spec §94): <see cref="Price"/> for a line's quantity x
/// unit price, <see cref="Line"/> for discounts worked out on a line, <see cref="Invoice"/> for a discount worked out on
/// the whole document and its share-out over the lines, <see cref="Tax"/> for each tax component, and
/// <see cref="ExchangeRate"/> for a recorded rate. Currency precision is each <see cref="Currency"/>'s own decimal
/// places; <see cref="CurrencyMethod"/> is how an amount converted into it is rounded.
/// </summary>
public sealed record RoundingRules(
    RoundingRule Price,
    RoundingRule Line,
    RoundingRule Invoice,
    RoundingRule Tax,
    RoundingRule ExchangeRate,
    RoundingMethod CurrencyMethod)
{
    /// <summary>Money columns hold 4 decimals, so rounding finer than that would be lost on save.</summary>
    public const int MaxAmountDecimals = 4;

    /// <summary>Exchange-rate columns hold 8 decimals.</summary>
    public const int MaxRateDecimals = 8;

    /// <summary>Exactly what the system did before rounding was configurable: 4 decimals half-to-even for every
    /// document figure, rates as stored, and conversions half away from zero at the currency's precision.</summary>
    public static readonly RoundingRules Default = new(
        new RoundingRule(4, RoundingMethod.HalfEven),
        new RoundingRule(4, RoundingMethod.HalfEven),
        new RoundingRule(4, RoundingMethod.HalfEven),
        new RoundingRule(4, RoundingMethod.HalfEven),
        new RoundingRule(MaxRateDecimals, RoundingMethod.HalfEven),
        RoundingMethod.HalfAwayFromZero);

    /// <summary>Rounds an amount converted into a currency to that currency's own precision.</summary>
    public decimal ToCurrency(decimal value, int currencyDecimals) => new RoundingRule(currencyDecimals, CurrencyMethod).Round(value);
}

/// <summary>
/// The Rounding Engine's configuration (spec §94): one row, edited in place by an administrator the way
/// <see cref="DiscountCalculationPolicy"/> is, and read by pricing, tax and currency conversion. With no row,
/// <see cref="RoundingRules.Default"/> applies, which reproduces the figures produced before this existed.
/// A draft priced under earlier rules is refused at posting (its re-priced figures would differ), as for any
/// other pricing configuration change.
/// </summary>
public sealed class RoundingPolicy : AuditableEntity
{
    public int PriceDecimals { get; private set; }

    public RoundingMethod PriceMethod { get; private set; }

    public int LineDecimals { get; private set; }

    public RoundingMethod LineMethod { get; private set; }

    public int InvoiceDecimals { get; private set; }

    public RoundingMethod InvoiceMethod { get; private set; }

    public int TaxDecimals { get; private set; }

    public RoundingMethod TaxMethod { get; private set; }

    public int ExchangeRateDecimals { get; private set; }

    public RoundingMethod ExchangeRateMethod { get; private set; }

    public RoundingMethod CurrencyMethod { get; private set; }

    /// <summary>The smallest coin cash is counted in (e.g. 0.05), or null when cash is paid to the cent. A cash payment
    /// may then settle an invoice whose balance is off by less than this, the difference going to the
    /// <see cref="PostingRuleEvents.CashRoundingDifference"/> accounts.</summary>
    public decimal? CashRoundingIncrement { get; private set; }

    private RoundingPolicy()
    {
    }

    public static RoundingPolicy Create(RoundingRules rules)
    {
        var policy = new RoundingPolicy();
        policy.Configure(rules);
        return policy;
    }

    public void Configure(RoundingRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        CheckAmount(rules.Price, "Price");
        CheckAmount(rules.Line, "Line");
        CheckAmount(rules.Invoice, "Invoice");
        CheckAmount(rules.Tax, "Tax");
        Check(rules.ExchangeRate, RoundingRules.MaxRateDecimals, "Exchange rate");

        if (!Enum.IsDefined(rules.CurrencyMethod))
            throw new ArgumentException("Currency rounding method must be a recognized value.", nameof(rules));

        (PriceDecimals, PriceMethod) = (rules.Price.Decimals, rules.Price.Method);
        (LineDecimals, LineMethod) = (rules.Line.Decimals, rules.Line.Method);
        (InvoiceDecimals, InvoiceMethod) = (rules.Invoice.Decimals, rules.Invoice.Method);
        (TaxDecimals, TaxMethod) = (rules.Tax.Decimals, rules.Tax.Method);
        (ExchangeRateDecimals, ExchangeRateMethod) = (rules.ExchangeRate.Decimals, rules.ExchangeRate.Method);
        CurrencyMethod = rules.CurrencyMethod;
    }

    public void SetCashRounding(decimal? increment)
    {
        if (increment is <= 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(increment), "The cash rounding increment must be more than 0 and at most 1.");

        CashRoundingIncrement = increment;
    }

    public RoundingRules ToRules() => new(
        new RoundingRule(PriceDecimals, PriceMethod),
        new RoundingRule(LineDecimals, LineMethod),
        new RoundingRule(InvoiceDecimals, InvoiceMethod),
        new RoundingRule(TaxDecimals, TaxMethod),
        new RoundingRule(ExchangeRateDecimals, ExchangeRateMethod),
        CurrencyMethod);

    private static void CheckAmount(RoundingRule rule, string name) => Check(rule, RoundingRules.MaxAmountDecimals, name);

    private static void Check(RoundingRule rule, int maxDecimals, string name)
    {
        ArgumentNullException.ThrowIfNull(rule);

        if (rule.Decimals < 0 || rule.Decimals > maxDecimals)
            throw new ArgumentOutOfRangeException(nameof(rule), $"{name} rounding must be to between 0 and {maxDecimals} decimals.");

        if (!Enum.IsDefined(rule.Method))
            throw new ArgumentException($"{name} rounding method must be a recognized value.", nameof(rule));
    }
}
