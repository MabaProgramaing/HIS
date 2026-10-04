using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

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

    /// <summary>
    /// Set when the batch arrived under a consignment agreement (spec §22): it is on our shelf but
    /// the supplier's property until it is used. Ownership is tracked here rather than as a stock
    /// status, because status answers "is this usable" and consigned stock has a usability status of
    /// its own -- a consigned batch can perfectly well be quarantined.
    /// </summary>
    public Guid? ConsignmentAgreementId { get; private set; }

    public bool IsConsigned => ConsignmentAgreementId is not null;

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

    /// <summary>Marks the batch as the supplier's property, held under the given agreement.</summary>
    public void MarkConsigned(Guid consignmentAgreementId)
    {
        if (consignmentAgreementId == Guid.Empty)
            throw new ArgumentException("Agreement is required.", nameof(consignmentAgreementId));

        ConsignmentAgreementId = consignmentAgreementId;
    }

    /// <summary>
    /// Transfers ownership to the hospital -- on consumption, or when the batch is bought outright.
    /// Irreversible by design: stock that has been paid for does not become the supplier's again.
    /// </summary>
    public void TakeOwnership() => ConsignmentAgreementId = null;

    /// <summary>
    /// Flags this lot as approaching expiry (spec §18.2, §36). Raised by the expiry sweep rather than
    /// stored, because "expiring soon" is a fact about today rather than a property of the lot: the
    /// same lot is not expiring soon a year earlier.
    /// </summary>
    public void RaiseExpiringSoon(int daysRemaining, decimal quantityAtRisk)
    {
        if (ExpiryDate is not { } expiry)
            throw new InvalidOperationException("This lot has no expiry date.");

        AddDomainEvent(new StockExpiringSoonDomainEvent(Id, ItemId, LotNumber, expiry, daysRemaining, quantityAtRisk));
    }

    /// <summary>Flags this lot as expired (spec §18.2, §36).</summary>
    public void RaiseExpired(decimal quantityExpired)
    {
        if (ExpiryDate is not { } expiry)
            throw new InvalidOperationException("This lot has no expiry date.");

        AddDomainEvent(new StockExpiredDomainEvent(Id, ItemId, LotNumber, expiry, quantityExpired));
    }

    /// <summary>
    /// Flags this lot as having fallen below the shelf life a picking policy requires (HIS-218).
    ///
    /// <para>
    /// <b>Raised by a sweep rather than at pick time, and that is the whole design question.</b>
    /// <c>PickLotSuggestionService</c> is a QUERY: raising from there would fire an alert every time
    /// somebody merely looked at pick candidates. "Below minimum shelf life" is a fact about the batch and
    /// the clock, like <see cref="RaiseExpiringSoon"/> above it, so it belongs to the same kind of sweep.
    /// </para>
    ///
    /// <para>
    /// The warehouse, the required days and whether policy blocks are passed in rather than read off the
    /// lot, because none of them is a property of the batch: a lot sits in balances across warehouses and
    /// the requirement comes from whichever <c>PickingStrategyPolicy</c> is most specific for that pairing.
    /// </para>
    /// </summary>
    public void RaiseMinimumShelfLifeViolation(
        Guid warehouseId, int remainingShelfLifeDays, int requiredShelfLifeDays, bool blocked)
    {
        if (ExpiryDate is not { } expiry)
            throw new InvalidOperationException("This lot has no expiry date.");

        AddDomainEvent(new MinimumShelfLifeViolationDetectedDomainEvent(
            ItemId, warehouseId, Id, LotNumber, expiry, remainingShelfLifeDays, requiredShelfLifeDays, blocked));
    }
}
