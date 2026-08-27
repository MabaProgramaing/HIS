using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Common;

/// <summary>
/// Resolves the <see cref="StockLot"/> for a lot number on a stock movement, creating the lot on
/// first receipt and enriching its attributes on later receipts (spec §35, §6.7). Callers add any
/// newly-created lot to the context; this helper never calls SaveChanges.
/// </summary>
public static class StockLotResolver
{
    public static async Task<StockLot?> ResolveOrCreateAsync(
        IApplicationDbContext dbContext,
        Guid itemId,
        string? lotNumber,
        DateOnly? expiryDate,
        DateOnly? manufacturingDate,
        Guid? manufacturerId,
        string? countryOfOrigin,
        Guid? supplierId,
        Guid? goodsReceiptId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(lotNumber))
            return null;

        var trimmed = lotNumber.Trim();

        var existing = await dbContext.StockLots
            .FirstOrDefaultAsync(l => l.ItemId == itemId && l.LotNumber == trimmed, cancellationToken);

        if (existing is not null)
        {
            existing.EnrichAttributes(expiryDate, manufacturingDate, manufacturerId, countryOfOrigin);
            return existing;
        }

        var lot = StockLot.Create(
            itemId, trimmed, expiryDate, manufacturingDate, manufacturerId, countryOfOrigin, supplierId, goodsReceiptId);
        dbContext.StockLots.Add(lot);
        return lot;
    }
}
