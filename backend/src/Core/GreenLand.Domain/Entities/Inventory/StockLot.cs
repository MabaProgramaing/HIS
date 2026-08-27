using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A received batch/lot of an item (spec §35 StockLot/Batch). Replaces the bare
/// <c>InventoryTransaction.LotNumber</c> string with a real record carrying expiry, manufacturing
/// date, manufacturer, country of origin and the receipt it arrived on — the anchor for FEFO
/// picking (P59), recall tracing (P64) and expiry management (§18). Unique per (item, lot number).
/// </summary>
public sealed class StockLot : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public string LotNumber { get; private set; } = null!;

    public DateOnly? ExpiryDate { get; private set; }

    public DateOnly? ManufacturingDate { get; private set; }

    public Guid? ManufacturerId { get; private set; }

    public string? CountryOfOrigin { get; private set; }

    public Guid? SupplierId { get; private set; }

    public Guid? ReceivedViaGoodsReceiptId { get; private set; }

    /// <summary>Set when a recall (P64) blocks this lot — no stock in a blocked lot may be issued.</summary>
    public bool IsRecallBlocked { get; private set; }

    private StockLot()
    {
    }

    public static StockLot Create(
        Guid itemId,
        string lotNumber,
        DateOnly? expiryDate = null,
        DateOnly? manufacturingDate = null,
        Guid? manufacturerId = null,
        string? countryOfOrigin = null,
        Guid? supplierId = null,
        Guid? receivedViaGoodsReceiptId = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (string.IsNullOrWhiteSpace(lotNumber))
            throw new ArgumentException("Lot number is required.", nameof(lotNumber));

        if (manufacturingDate is { } mfg && expiryDate is { } exp && mfg > exp)
            throw new ArgumentException("Manufacturing date cannot be after the expiry date.", nameof(manufacturingDate));

        return new StockLot
        {
            ItemId = itemId,
            LotNumber = lotNumber.Trim(),
            ExpiryDate = expiryDate,
            ManufacturingDate = manufacturingDate,
            ManufacturerId = manufacturerId,
            CountryOfOrigin = string.IsNullOrWhiteSpace(countryOfOrigin) ? null : countryOfOrigin.Trim(),
            SupplierId = supplierId,
            ReceivedViaGoodsReceiptId = receivedViaGoodsReceiptId,
        };
    }

    /// <summary>Backfills lot attributes captured after first receipt (e.g. a second GRN records the manufacturer).</summary>
    public void EnrichAttributes(
        DateOnly? expiryDate, DateOnly? manufacturingDate, Guid? manufacturerId, string? countryOfOrigin)
    {
        ExpiryDate ??= expiryDate;
        ManufacturingDate ??= manufacturingDate;
        ManufacturerId ??= manufacturerId;
        if (string.IsNullOrWhiteSpace(CountryOfOrigin) && !string.IsNullOrWhiteSpace(countryOfOrigin))
            CountryOfOrigin = countryOfOrigin.Trim();
    }

    public void BlockForRecall() => IsRecallBlocked = true;

    public void ReleaseRecallBlock() => IsRecallBlocked = false;
}
