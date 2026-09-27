using GreenLand.Application.Features.Billing.Tax;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Currencies;

/// <summary>
/// How a credit/debit note's amount divides between revenue/expense accounts and tax, in the invoice's currency and in
/// the base currency (spec §11, §44). The base side is anchored on what the note clears off the receivable/payable at
/// the invoice's rate (<paramref name="BaseShare"/>) and on the base-currency tax the reversed tax transactions record;
/// the revenue/expense accounts take the rest -- so the note's entry balances and the tax reports fall by exactly the
/// tax taken back. For a base-currency invoice both sides are the same figures.
/// </summary>
public sealed record NoteAmounts(
    decimal Tax,
    decimal BaseShare,
    IReadOnlyList<(Guid AccountId, decimal Amount, decimal BaseAmount)> Accounts,
    IReadOnlyList<(Guid TaxAccountId, decimal Amount, decimal BaseAmount)> TaxAccounts)
{
    /// <param name="share">The note's fraction of the invoice; 1 takes back everything still open.</param>
    /// <param name="taxAlreadyTakenBack">Invoice-currency tax earlier standing notes took back, so the last note clears
    /// exactly the rest.</param>
    public static NoteAmounts Compute(
        DocumentCurrencyContext money,
        decimal noteAmount,
        decimal share,
        decimal invoiceTaxTotal,
        decimal taxAlreadyTakenBack,
        decimal baseShare,
        IReadOnlyList<TaxTransaction> taxReversals,
        IReadOnlyList<(Guid Key, decimal Weight)> accountWeights,
        Guid fallbackAccountId)
    {
        var rounding = money.Rounding;
        var taxBaseByAccount = taxReversals
            .GroupBy(t => t.TaxAccountId)
            .Select(g => (g.Key, Weight: -g.Sum(t => t.TaxAmount)))
            .Where(t => t.Weight != 0)
            .ToList();
        var taxBase = taxBaseByAccount.Sum(t => t.Weight);

        decimal tax;
        List<(Guid, decimal, decimal)> taxAccounts;

        if (money.Currency.IsBaseCurrency)
        {
            tax = taxBase;
            taxAccounts = taxBaseByAccount.Select(t => (t.Key, t.Weight, t.Weight)).ToList();
        }
        else
        {
            var proportional = share >= 1 ? invoiceTaxTotal - taxAlreadyTakenBack : rounding.Tax.Round(invoiceTaxTotal * share);
            tax = taxBase == 0 ? 0m : Math.Clamp(proportional, 0m, noteAmount);

            var split = TaxReversal.Split(tax, taxBaseByAccount, rounding.Tax).ToDictionary(p => p.Key, p => p.Amount);
            taxAccounts = taxBaseByAccount.Select(t => (t.Key, split.GetValueOrDefault(t.Key), t.Weight)).ToList();
        }

        var net = noteAmount - tax;
        var accountSplit = TaxReversal.Split(net, accountWeights, rounding.Line);

        if (accountSplit.Count == 0 && net > 0)
            accountSplit = [(fallbackAccountId, net)];

        List<(Guid, decimal, decimal)> accounts;

        if (money.Currency.IsBaseCurrency)
        {
            accounts = accountSplit.Select(a => (a.Key, a.Amount, a.Amount)).ToList();
        }
        else
        {
            var baseSplit = TaxReversal.Split(baseShare - taxBase, accountSplit.Select(a => (a.Key, a.Amount)).ToList(), money.BaseRounding)
                .ToDictionary(p => p.Key, p => p.Amount);
            accounts = accountSplit.Select(a => (a.Key, a.Amount, baseSplit.GetValueOrDefault(a.Key))).ToList();
        }

        return new NoteAmounts(tax, baseShare, accounts, taxAccounts);
    }
}
