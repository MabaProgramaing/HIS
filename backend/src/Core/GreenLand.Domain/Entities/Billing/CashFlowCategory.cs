namespace GreenLand.Domain.Entities.Billing;

/// <summary>Which section of the Cash Flow Statement (spec §6) a non-cash account's activity
/// belongs to, when that activity is the counterpart of an entry that also moved cash. Only
/// meaningful on an account where <see cref="Account.IsCashAccount"/> is false -- see that
/// property's remarks.</summary>
public enum CashFlowCategory
{
    Operating,
    Investing,
    Financing
}
