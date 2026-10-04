using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PriceLists.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PriceLists.Queries.GetItemPrice;

/// <summary>Resolves the single applicable price for an item/quantity/date from among however many
/// tiers a price list carries for that item (spec §17 Tier/Quantity Pricing, §18 Effective From/To).
/// Materializes the item's own lines and filters/orders with <see cref="GreenLand.Domain.Entities.Billing.PriceListLine.AppliesTo"/>
/// in memory rather than translating its conditions to SQL -- the same reasoning behind every other
/// reporting handler's materialize-then-aggregate pattern this session. Among however many
/// qualifying tiers match, the best-fit one is the highest <c>MinimumQuantity</c> the quantity still
/// clears (the deepest discount the order size earns), and among ties for that, the most recently
/// effective one (a newer line intentionally supersedes an older one covering the same range).</summary>
public sealed class GetItemPriceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetItemPriceQuery, Result<ResolvedItemPriceDto>>
{
    public async Task<Result<ResolvedItemPriceDto>> Handle(GetItemPriceQuery request, CancellationToken cancellationToken)
    {
        var lines = await dbContext.PriceListLines.AsNoTracking()
            .Where(l => l.PriceListId == request.PriceListId && l.ItemId == request.ItemId)
            .ToListAsync(cancellationToken);

        var match = lines
            .Where(l => l.AppliesTo(request.ItemId, request.Quantity, request.AsOfDate))
            .OrderByDescending(l => l.MinimumQuantity)
            .ThenByDescending(l => l.EffectiveFrom)
            .FirstOrDefault();

        if (match is null)
            return Result.Failure<ResolvedItemPriceDto>(Error.NotFound(
                "PriceListLine.NoMatch", $"No price list line covers item '{request.ItemId}' for quantity {request.Quantity} as of {request.AsOfDate}."));

        return Result.Success(new ResolvedItemPriceDto(request.ItemId, request.Quantity, request.AsOfDate, match.Price, match.Id));
    }
}
