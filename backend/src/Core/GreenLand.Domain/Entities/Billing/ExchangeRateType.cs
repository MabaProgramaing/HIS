namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// Which of a currency's published rates a figure is (spec §45). Banks quote a buying rate (what they give for foreign
/// currency received), a selling rate (what they charge for foreign currency paid out) and a mid/average rate. Receivables
/// and receipts convert at the buying rate, payables and payments at the selling rate, and valuations (revaluation,
/// journals) at the average -- each falling back to the average when its own rate is not recorded.
/// </summary>
public enum ExchangeRateType
{
    Average = 1,
    Buying = 2,
    Selling = 3,
}
