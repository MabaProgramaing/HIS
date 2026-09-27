using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One posted period-end revaluation of a single (Account, Currency) foreign-currency
/// exposure (spec §46 Period-End Currency Revaluation) -- an immutable ledger entry, never updated
/// or deleted, the same "derive, don't store" precedent <see cref="DepreciationEntry"/> already
/// follows for its own periodic run. <see cref="AdjustmentAmount"/> is signed Debit-minus-Credit,
/// matching every other subledger balance in this codebase (see <c>GetTaxReconciliationQueryHandler</c>):
/// positive always means "post a Debit to the account, a Credit to the Gain account", and negative
/// the reverse, regardless of whether the revalued account is Debit-normal or Credit-normal --
/// moving a Debit-minus-Credit balance in the positive direction is a gain either way (an asset
/// becoming more valuable, or a liability becoming cheaper to settle), so no per-account-type
/// branching is needed.</summary>
public sealed class CurrencyRevaluationEntry : AuditableEntity
{
    public Guid AccountId { get; private set; }

    public string CurrencyCode { get; private set; } = null!;

    public DateOnly PeriodEndDate { get; private set; }

    /// <summary>The account's net foreign-currency exposure (Debit-minus-Credit, in
    /// <see cref="CurrencyCode"/>) this run revalued -- kept for audit even though it isn't itself
    /// summed across runs (only <see cref="AdjustmentAmount"/> is, to get the next run's starting
    /// point).</summary>
    public decimal ForeignBalance { get; private set; }

    public decimal RateUsed { get; private set; }

    /// <summary>The Debit-minus-Credit change posted to the account this run, in base currency. Zero
    /// is never recorded -- a run that finds nothing to adjust is rejected rather than leaving a
    /// no-op audit row (see <c>RunCurrencyRevaluationCommandHandler</c>).</summary>
    public decimal AdjustmentAmount { get; private set; }

    public Guid JournalEntryId { get; private set; }

    private CurrencyRevaluationEntry()
    {
    }

    /// <summary>The group company whose exposure was revalued; null when the account was revalued as a whole.</summary>
    public Guid? CompanyId { get; private set; }

    public void AssignCompany(Guid? companyId)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        CompanyId = companyId;
    }

    public static CurrencyRevaluationEntry Create(
        Guid accountId, string currencyCode, DateOnly periodEndDate, decimal foreignBalance, decimal rateUsed, decimal adjustmentAmount, Guid journalEntryId)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("Account is required.", nameof(accountId));

        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new ArgumentException("Currency code must be a 3-letter ISO 4217 code.", nameof(currencyCode));

        if (rateUsed <= 0)
            throw new ArgumentOutOfRangeException(nameof(rateUsed), "Exchange rate must be greater than zero.");

        if (adjustmentAmount == 0)
            throw new ArgumentOutOfRangeException(nameof(adjustmentAmount), "A revaluation with no adjustment has nothing to record.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        return new CurrencyRevaluationEntry
        {
            AccountId = accountId,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            PeriodEndDate = periodEndDate,
            ForeignBalance = foreignBalance,
            RateUsed = rateUsed,
            AdjustmentAmount = adjustmentAmount,
            JournalEntryId = journalEntryId
        };
    }
}
