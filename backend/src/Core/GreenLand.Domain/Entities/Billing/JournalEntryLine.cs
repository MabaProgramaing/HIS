using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One debit or credit line within a <see cref="JournalEntry"/> (spec §1-2). Carries both the
/// transaction-currency amount and its base-currency equivalent (spec §44) -- <see cref="JournalEntry"/>'s
/// balance invariant is checked on the base-currency amounts, since lines in different transaction
/// currencies can't be summed directly. Converting <see cref="DebitAmount"/>/<see cref="CreditAmount"/>
/// via <see cref="ExchangeRate"/> (rounding, rate source/date) is an application-layer concern (spec §45,
/// §94 Rounding Engine) -- the caller supplies the already-converted base amounts here.</summary>
public sealed class JournalEntryLine : AuditableEntity
{
    public Guid JournalEntryId { get; private set; }

    public Guid AccountId { get; private set; }

    public string? Description { get; private set; }

    public string CurrencyCode { get; private set; } = null!;

    public decimal ExchangeRate { get; private set; }

    public decimal DebitAmount { get; private set; }

    public decimal CreditAmount { get; private set; }

    public decimal BaseCurrencyDebitAmount { get; private set; }

    public decimal BaseCurrencyCreditAmount { get; private set; }

    /// <summary>Accounting dimensions (spec §7) -- optional so existing lines/callers keep working;
    /// only Cost Center and Profit Center exist so far (spec §8-9). Company/Branch/Department/
    /// Project/Business Unit/Employee/Sales Channel/Region/Contract/Custom are not built yet.</summary>
    public Guid? CostCenterId { get; private set; }

    public Guid? ProfitCenterId { get; private set; }

    private JournalEntryLine()
    {
    }

    public static JournalEntryLine Create(
        Guid accountId,
        decimal debitAmount,
        decimal creditAmount,
        string currencyCode,
        decimal exchangeRate,
        decimal baseCurrencyDebitAmount,
        decimal baseCurrencyCreditAmount,
        string? description = null,
        Guid? costCenterId = null,
        Guid? profitCenterId = null)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("Account is required.", nameof(accountId));

        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.", nameof(currencyCode));

        if (exchangeRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(exchangeRate), "Exchange rate must be greater than zero.");

        if (debitAmount < 0 || creditAmount < 0)
            throw new ArgumentException("Debit/credit amounts cannot be negative.", nameof(debitAmount));

        if (debitAmount > 0 == creditAmount > 0)
            throw new ArgumentException("Exactly one of debit or credit amount must be greater than zero.", nameof(debitAmount));

        if (baseCurrencyDebitAmount > 0 != debitAmount > 0 || baseCurrencyCreditAmount > 0 != creditAmount > 0)
            throw new ArgumentException("Base-currency debit/credit sides must match the transaction-currency debit/credit sides.");

        return new JournalEntryLine
        {
            AccountId = accountId,
            Description = description?.Trim(),
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            ExchangeRate = exchangeRate,
            DebitAmount = debitAmount,
            CreditAmount = creditAmount,
            BaseCurrencyDebitAmount = baseCurrencyDebitAmount,
            BaseCurrencyCreditAmount = baseCurrencyCreditAmount,
            CostCenterId = costCenterId,
            ProfitCenterId = profitCenterId
        };
    }

    internal void AssignToJournalEntry(Guid journalEntryId) => JournalEntryId = journalEntryId;
}
