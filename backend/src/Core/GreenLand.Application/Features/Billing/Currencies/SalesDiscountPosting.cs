using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Currencies;

/// <summary>
/// Books sales discounts to their own account (spec §11) when the <see cref="PostingRuleEvents.SalesDiscountGranted"/>
/// rule names one. Works on revenue lines already split net per account -- by the invoice, a credit note or a return --
/// and grosses each back up by that account's own discount-to-net ratio, so revenue is credited at the undiscounted price
/// and the discount debited separately, the two netting to exactly the net figure the split produced. A note or return
/// taking back part of an invoice therefore takes back the same part of its discount.
/// </summary>
public static class SalesDiscountPosting
{
    /// <summary>The sales discount account, or null when discounts are netted off revenue.</summary>
    public static async Task<Guid?> AccountAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.PostingRules.AsNoTracking()
            .Where(r => r.Event == PostingRuleEvents.SalesDiscountGranted && r.IsActive)
            .Select(r => r.DebitAccountId)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Each revenue account's discount per unit of net revenue on these lines.</summary>
    public static IReadOnlyDictionary<Guid, decimal> Ratios(IEnumerable<SalesInvoiceLine> lines) =>
        lines.GroupBy(l => l.RevenueAccountId)
            .Where(g => g.Sum(l => l.NetAmount) != 0 && g.Sum(l => l.DiscountAmount) != 0)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.DiscountAmount) / g.Sum(l => l.NetAmount));

    /// <summary>The revenue lines grossed up, and the discount (document and base currency) to set against them. With
    /// no discount account the lines come back as they are and the discount is zero.</summary>
    public static (IReadOnlyList<(Guid AccountId, decimal Amount, decimal BaseAmount)> Revenue, decimal Discount, decimal DiscountBase) GrossUp(
        IReadOnlyList<(Guid AccountId, decimal Amount, decimal BaseAmount)> netRevenue,
        IReadOnlyDictionary<Guid, decimal> ratios,
        Guid? discountAccountId,
        RoundingRule rounding,
        RoundingRule baseRounding)
    {
        if (discountAccountId is null || ratios.Count == 0)
            return (netRevenue, 0m, 0m);

        var revenue = new List<(Guid, decimal, decimal)>();
        decimal discount = 0m, discountBase = 0m;

        foreach (var (accountId, amount, baseAmount) in netRevenue)
        {
            var ratio = ratios.GetValueOrDefault(accountId);
            var share = rounding.Round(amount * ratio);
            var baseShare = baseRounding.Round(baseAmount * ratio);

            revenue.Add((accountId, amount + share, baseAmount + baseShare));
            discount += share;
            discountBase += baseShare;
        }

        return (revenue, discount, discountBase);
    }
}
