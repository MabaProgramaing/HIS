using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// One sighting of one tag by one reader (spec §26).
///
/// Append-only, like the inventory ledger and for the same reason: a read is a statement that
/// something was observed at a time and place, and observations are not editable after the fact.
///
/// <b>Reads are not movements.</b> A portal sees a tag because a trolley went past, because someone
/// walked through with a box, or because the tag was simply within range of an over-powered antenna
/// on the other side of a plasterboard wall. Turning every read into a stock movement would fill the
/// ledger with transfers that never happened, so a read updates where the tag was last seen and
/// nothing else — deciding that a movement occurred is a separate, deliberate step.
/// </summary>
public sealed class RfidRead : AuditableEntity
{
    public string Epc { get; private set; } = null!;

    /// <summary>Which reader saw it. A free-text-free identifier supplied by the reader estate.</summary>
    public string ReaderCode { get; private set; } = null!;

    public Guid? WarehouseId { get; private set; }

    public Guid? LocationId { get; private set; }

    public DateTimeOffset ReadAt { get; private set; }

    /// <summary>Signal strength, where the reader reports it. Useful for telling "passed through" from "sat nearby".</summary>
    public int? SignalStrength { get; private set; }

    /// <summary>The registered tag this read matched, or null for a tag nobody has registered.</summary>
    public Guid? RfidTagId { get; private set; }

    public Guid? ItemId { get; private set; }

    /// <summary>
    /// True when the read named an EPC with no registered tag. Kept rather than discarded: an
    /// unregistered tag reading at a hospital door is exactly the thing worth looking at, and dropping
    /// it on the floor would make the system silent about the case it should be loudest about.
    /// </summary>
    public bool IsUnknownTag { get; private set; }

    private RfidRead()
    {
    }

    public static RfidRead Create(
        string epc,
        string readerCode,
        DateTimeOffset readAt,
        Guid? warehouseId = null,
        Guid? locationId = null,
        int? signalStrength = null,
        RfidTag? tag = null)
    {
        var normalised = EpcDecoder.Normalise(epc)
            ?? throw new ArgumentException("An EPC is hexadecimal.", nameof(epc));

        if (string.IsNullOrWhiteSpace(readerCode))
            throw new ArgumentException("A read has to say which reader made it.", nameof(readerCode));

        return new RfidRead
        {
            Epc = normalised,
            ReaderCode = readerCode.Trim().ToUpperInvariant(),
            ReadAt = readAt,
            WarehouseId = warehouseId,
            LocationId = locationId,
            SignalStrength = signalStrength,
            RfidTagId = tag?.Id,
            ItemId = tag?.ItemId,
            IsUnknownTag = tag is null,
        };
    }
}
