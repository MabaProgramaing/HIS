using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax;

/// <summary>An invoice's tax transaction and how much of it no standing credit/debit note or return has taken
/// back yet.</summary>
public sealed record OpenTaxTransaction(TaxTransaction Original, decimal RemainingTaxable, decimal RemainingTax);

/// <summary>A tax transaction to take back, <see cref="Share"/> being the fraction of the original (0..1]; 1 takes back
/// everything still open.</summary>
public sealed record TaxReversalPortion(OpenTaxTransaction Open, decimal Share);

/// <summary>
/// Takes tax back off a posted invoice (spec §11, §81, §184-185): a credit/debit note reverses its proportional
/// share of every tax transaction the invoice recorded, a return reverses the returned lines' own. Each reversal is
/// capped at what is still open, so a run of partial notes can never take back more tax than was charged, whatever
/// their rounding. Reversals whose document was later cancelled (their entry reversed) count as not having happened.
/// </summary>
public static class TaxReversal
{
    public static async Task<IReadOnlyList<OpenTaxTransaction>> LoadOpenAsync(
        IApplicationDbContext dbContext, Guid invoiceJournalEntryId, CancellationToken cancellationToken)
    {
        var originals = await dbContext.TaxTransactions.AsNoTracking()
            .Where(t => t.JournalEntryId == invoiceJournalEntryId && t.ReversesTaxTransactionId == null)
            .ToListAsync(cancellationToken);

        if (originals.Count == 0)
            return [];

        var originalIds = originals.Select(t => t.Id).ToList();

        var standingReversals = await dbContext.TaxTransactions.AsNoTracking()
            .Where(t => t.ReversesTaxTransactionId != null && originalIds.Contains(t.ReversesTaxTransactionId.Value))
            .Join(dbContext.JournalEntries.AsNoTracking(), t => t.JournalEntryId, e => e.Id,
                (t, e) => new { t.ReversesTaxTransactionId, t.TaxableAmount, t.TaxAmount, e.Status })
            .Where(t => t.Status != JournalEntryStatus.Reversed)
            .ToListAsync(cancellationToken);

        var reversedById = standingReversals
            .GroupBy(r => r.ReversesTaxTransactionId!.Value)
            .ToDictionary(g => g.Key, g => (Taxable: g.Sum(r => r.TaxableAmount), Tax: g.Sum(r => r.TaxAmount)));

        return originals
            .Select(o =>
            {
                var reversed = reversedById.GetValueOrDefault(o.Id);
                return new OpenTaxTransaction(o, o.TaxableAmount + reversed.Taxable, o.TaxAmount + reversed.Tax);
            })
            .ToList();
    }

    public static IReadOnlyList<TaxTransaction> Reverse(
        IEnumerable<TaxReversalPortion> portions,
        RoundingRule taxRounding,
        DateOnly transactionDate,
        Guid fiscalPeriodId,
        Guid journalEntryId,
        string description)
    {
        var reversals = new List<TaxTransaction>();

        foreach (var (open, share) in portions)
        {
            if (share <= 0 || open.RemainingTaxable <= 0)
                continue;

            // A share of 1 means "whatever is still open", so the last of a run of partial notes clears the
            // rounding left behind by the earlier ones instead of leaving a fraction of a cent on the tax return.
            var taxable = share >= 1 ? open.RemainingTaxable : Math.Min(taxRounding.Round(open.Original.TaxableAmount * share), open.RemainingTaxable);
            var tax = share >= 1 ? open.RemainingTax : Math.Min(taxRounding.Round(open.Original.TaxAmount * share), open.RemainingTax);

            if (taxable <= 0)
                continue;

            reversals.Add(open.Original.Reverse(taxable, Math.Max(tax, 0m), transactionDate, fiscalPeriodId, journalEntryId, description));
        }

        return reversals;
    }

    /// <summary>Splits <paramref name="total"/> over <paramref name="weights"/> in proportion, the rounding
    /// remainder going to the largest weight so the parts always add up to the total exactly.</summary>
    public static IReadOnlyList<(Guid Key, decimal Amount)> Split(decimal total, IReadOnlyList<(Guid Key, decimal Weight)> weights, RoundingRule rounding)
    {
        var positive = weights.Where(w => w.Weight > 0).ToList();

        if (positive.Count == 0 || total == 0)
            return [];

        var weightTotal = positive.Sum(w => w.Weight);
        var parts = positive.Select(w => (w.Key, Amount: rounding.Round(total * w.Weight / weightTotal))).ToList();
        var remainder = total - parts.Sum(p => p.Amount);

        if (remainder != 0)
        {
            var largest = parts.IndexOf(parts.MaxBy(p => p.Amount));
            parts[largest] = (parts[largest].Key, parts[largest].Amount + remainder);
        }

        return parts;
    }
}
