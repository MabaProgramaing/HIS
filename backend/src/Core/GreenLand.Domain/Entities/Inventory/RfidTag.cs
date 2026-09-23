using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>What state a tag is in. A tag outlives the thing it was stuck to, so retirement matters.</summary>
public enum RfidTagStatus
{
    Active = 1,

    /// <summary>Deliberately taken out of service — the item was consumed, or the tag was replaced.</summary>
    Retired = 2,

    /// <summary>Stopped reading where it should. Kept, because a tag that reappears is information.</summary>
    Lost = 3,
}

/// <summary>
/// One RFID tag and what it is stuck to (spec §26, §35).
///
/// RFID is not a faster barcode. A barcode is read one at a time, deliberately, by a person pointing
/// a scanner; a portal reads every tag that passes through it, unattended, several times a second.
/// That difference is the reason this is a stored entity rather than a decoded string: the read tells
/// you an EPC was near a doorway, and only a registration says which item, lot or serialised unit
/// that EPC belongs to.
///
/// The binding is deliberately three optional levels. A tag on a pallet of gauze binds to the item;
/// a tag on a carton binds to the lot; a tag on an implant binds to the individual serial. Forcing
/// one level would either lose the batch on the carton or invent a serial for the pallet.
/// </summary>
public sealed class RfidTag : AuditableEntity
{
    /// <summary>The Electronic Product Code, as uppercase hex. Unique — an EPC identifies one physical tag.</summary>
    public string Epc { get; private set; } = null!;

    public EpcScheme Scheme { get; private set; }

    /// <summary>
    /// The GTIN the EPC decodes to, where it decodes to one. Recorded at registration so a read can be
    /// resolved to a product without re-deriving it on every pass of every portal.
    /// </summary>
    public string? DecodedGtin { get; private set; }

    /// <summary>The per-unit serial an SGTIN carries, which is what makes RFID unit-level rather than product-level.</summary>
    public string? DecodedSerial { get; private set; }

    public Guid? ItemId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public Guid? StockSerialId { get; private set; }

    public RfidTagStatus Status { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    /// <summary>Where this tag was last seen, maintained by read ingestion rather than set by hand.</summary>
    public Guid? LastSeenWarehouseId { get; private set; }

    public Guid? LastSeenLocationId { get; private set; }

    public DateTimeOffset? LastSeenAt { get; private set; }

    private RfidTag()
    {
    }

    public static RfidTag Create(
        string epc,
        DateTimeOffset assignedAt,
        Guid? itemId = null,
        Guid? stockLotId = null,
        Guid? stockSerialId = null)
    {
        var normalised = EpcDecoder.Normalise(epc)
            ?? throw new ArgumentException("An EPC is hexadecimal.", nameof(epc));

        var decoded = EpcDecoder.Decode(normalised);

        return new RfidTag
        {
            Epc = normalised,
            Scheme = decoded.Scheme,
            DecodedGtin = decoded.Gtin,
            DecodedSerial = decoded.Serial,
            ItemId = itemId,
            StockLotId = stockLotId,
            StockSerialId = stockSerialId,
            Status = RfidTagStatus.Active,
            AssignedAt = assignedAt,
        };
    }

    /// <summary>Binds the tag to what it is actually on, which is often known after the tag is encoded.</summary>
    public void BindTo(Guid? itemId, Guid? stockLotId, Guid? stockSerialId)
    {
        ItemId = itemId;
        StockLotId = stockLotId;
        StockSerialId = stockSerialId;
    }

    /// <summary>
    /// Records a sighting. Kept on the tag as well as in the read log because "where is it now" is the
    /// question asked constantly and "every place it has ever been" is the question asked rarely.
    /// </summary>
    public void Seen(DateTimeOffset at, Guid? warehouseId, Guid? locationId)
    {
        // Reads arrive out of order from buffering readers; an older sighting must not overwrite a
        // newer one, or a tag walks backwards through the building.
        if (LastSeenAt is { } previous && previous >= at)
            return;

        LastSeenAt = at;
        LastSeenWarehouseId = warehouseId;
        LastSeenLocationId = locationId;

        if (Status == RfidTagStatus.Lost)
            Status = RfidTagStatus.Active;
    }

    public void Retire() => Status = RfidTagStatus.Retired;

    public void MarkLost() => Status = RfidTagStatus.Lost;
}
