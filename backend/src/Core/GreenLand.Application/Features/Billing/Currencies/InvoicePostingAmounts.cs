using GreenLand.Application.Features.Billing.Tax;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Currencies;

/// <summary>
/// The base-currency side of an invoice's journal entry (spec §44). The receivable/payable carries the converted grand
/// total, the tax account the base-currency tax the <see cref="TaxTransaction"/>s record (so the ledger and the tax
/// reports agree), and the revenue/expense accounts share what is left in proportion to their own amounts -- converting
/// each line on its own could leave the entry a fraction out of balance. A base-currency invoice keeps its figures
/// exactly as priced.
/// </summary>
public sealed record InvoicePostingAmounts(
    decimal DocumentBase, decimal TaxBase, IReadOnlyList<(Guid AccountId, decimal Amount, decimal BaseAmount)> Accounts)
{
    public static InvoicePostingAmounts Split(
        DocumentCurrencyContext money,
        decimal documentTotal,
        decimal taxTotal,
        IReadOnlyList<TaxTransaction> taxTransactions,
        IReadOnlyList<(Guid Key, decimal Weight)> accountAmounts)
    {
        if (money.Currency.IsBaseCurrency)
            return new(documentTotal, taxTotal, accountAmounts.Select(a => (a.Key, a.Weight, a.Weight)).ToList());

        var documentBase = money.ToBase(documentTotal);
        var taxBase = taxTransactions.Sum(t => t.TaxAmount);
        var shares = TaxReversal.Split(documentBase - taxBase, accountAmounts, money.BaseRounding).ToDictionary(p => p.Key, p => p.Amount);

        return new(
            documentBase,
            taxBase,
            accountAmounts.Where(a => a.Weight != 0).Select(a => (a.Key, a.Weight, shares.GetValueOrDefault(a.Key))).ToList());
    }
}
