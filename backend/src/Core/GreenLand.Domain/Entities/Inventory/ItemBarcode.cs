using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// What kind of code this is (spec §26). The distinction matters at the scanner: a GS1 DataMatrix
/// carries lot and expiry alongside the product number, whereas a plain EAN-13 identifies only the
/// product — so the same scan means very different things depending on the symbology.
/// </summary>
public enum BarcodeType
{
    /// <summary>Plain product code (EAN-13, UPC-A). Identifies the item and nothing else.</summary>
    Ean13 = 1,
    Upc = 2,

    /// <summary>GS1-128 / DataMatrix carrying application identifiers: GTIN, lot, expiry, serial.</summary>
    Gs1 = 3,

    /// <summary>A code the hospital printed itself, for items that arrive unlabelled.</summary>
    Internal = 4,

    /// <summary>Manufacturer's own scheme that fits none of the above.</summary>
    Other = 5,
}

/// <summary>
/// One of possibly several barcodes that identify an item (spec §26).
///
/// <see cref="Item.Barcode"/> holds a single string, which is not how stock actually arrives: the same
/// product carries a manufacturer GTIN on the unit, a different code on the carton, and often a
/// hospital-printed label on top of both. A scanner has to resolve any of them to the same item, and a
/// one-string field silently makes two of the three unscannable.
///
/// The pack size is recorded because a carton barcode that resolves to the item without saying it
/// means 24 units is how a receipt gets booked as 1 instead of 24.
/// </summary>
public sealed class ItemBarcode : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public string Code { get; private set; } = null!;

    public BarcodeType Type { get; private set; }

    /// <summary>Units of the item's base UOM this code represents. A carton code is not one unit.</summary>
    public decimal UnitsPerScan { get; private set; }

    /// <summary>The code printed on the item itself, used when a label has to be reprinted.</summary>
    public bool IsPrimary { get; private set; }

    public bool IsActive { get; private set; }

    public string? Notes { get; private set; }

    private ItemBarcode()
    {
    }

    public static ItemBarcode Create(
        Guid itemId,
        string code,
        BarcodeType type = BarcodeType.Ean13,
        decimal unitsPerScan = 1m,
        bool isPrimary = false,
        string? notes = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("A barcode needs a code.", nameof(code));

        if (unitsPerScan <= 0)
            throw new ArgumentOutOfRangeException(nameof(unitsPerScan), "A scan must represent at least some quantity.");

        return new ItemBarcode
        {
            ItemId = itemId,
            Code = code.Trim(),
            Type = type,
            UnitsPerScan = unitsPerScan,
            IsPrimary = isPrimary,
            IsActive = true,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public void MakePrimary() => IsPrimary = true;

    public void ClearPrimary() => IsPrimary = false;

    /// <summary>
    /// Retires a code without deleting it. Deleting would orphan the history: a receipt booked against
    /// a code the supplier has since stopped using still needs that code to resolve when someone reads
    /// the audit trail.
    /// </summary>
    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}

/// <summary>
/// What a GS1 barcode decoded to (spec §26). A value object — parsing produces one, nothing stores it.
///
/// The reason this exists at all: a GS1 DataMatrix on a drug carton encodes the product, the batch and
/// the expiry in a single scan. Reading only the product number and asking a nurse to key the batch by
/// hand throws away the part that makes scanning safer than typing, and is exactly how the wrong batch
/// gets recorded against a patient.
/// </summary>
public sealed record Gs1ParseResult(
    string? Gtin,
    string? LotNumber,
    DateOnly? ExpiryDate,
    DateOnly? ProductionDate,
    string? SerialNumber,
    decimal? Quantity,
    IReadOnlyList<string> UnrecognisedSegments,
    string? Sscc = null,
    string? InternalReference = null)
{
    public bool HasAnything =>
        Gtin is not null || LotNumber is not null || ExpiryDate is not null
        || SerialNumber is not null || Sscc is not null || InternalReference is not null;

    /// <summary>
    /// A label that carries an SSCC and no GTIN is a <i>logistics</i> label — the pallet or shipment
    /// wrapper, not a product. Scanning it should look up a shipment, not fail to find an item, which
    /// is what it did while AI 00 was being discarded.
    /// </summary>
    public bool IsLogisticsUnit => Sscc is not null && Gtin is null;
}

/// <summary>
/// Decodes GS1 application-identifier strings (spec §26).
///
/// GS1 encodes a sequence of (application identifier, value) pairs. Some AIs have a fixed length and
/// run straight into the next one; others are variable-length and are terminated by the FNC1 separator
/// (transmitted as GS, 0x1D) or by the end of the string. Getting that distinction wrong is what makes
/// naive parsers read a lot number as part of an expiry date.
///
/// Only the AIs the hospital actually needs are decoded. Anything else is returned verbatim in
/// <see cref="Gs1ParseResult.UnrecognisedSegments"/> rather than silently dropped, so a code that
/// carries something unexpected is visible instead of quietly half-read.
/// </summary>
public static class Gs1Parser
{
    private const char GroupSeparator = (char)0x1D;

    /// <summary>Fixed-length AIs: (identifier, length of the value that follows).</summary>
    private static readonly Dictionary<string, int> FixedLengthAis = new()
    {
        ["00"] = 18, // SSCC
        ["01"] = 14, // GTIN
        ["11"] = 6,  // production date
        ["15"] = 6,  // best-before
        ["17"] = 6,  // expiry
    };

    /// <summary>Variable-length AIs we care about, with their maximum value length.</summary>
    private static readonly Dictionary<string, int> VariableLengthAis = new()
    {
        ["10"] = 20, // batch/lot
        ["21"] = 20, // serial
        ["30"] = 8,  // variable count
        // Company-internal (AI 91): what a dispense label carries when it has no GTIN to hang the
        // serial on -- GS1 lets 21 exist only beside 01, and 91 has no such requirement.
        ["91"] = 90,
    };

    public static Gs1ParseResult Parse(string? raw)
    {
        var unrecognised = new List<string>();

        if (string.IsNullOrWhiteSpace(raw))
            return new Gs1ParseResult(null, null, null, null, null, null, unrecognised);

        // Scanners emit the FNC1 separator in several conventions; normalise them all to 0x1D.
        var input = raw.Trim()
            .Replace("<GS>", GroupSeparator.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("␝", GroupSeparator.ToString(), StringComparison.Ordinal);

        // A leading ]d2 / ]C1 symbology identifier is part of the transmission, not the data.
        if (input.StartsWith(']') && input.Length > 3)
            input = input[3..];

        string? gtin = null, lot = null, serial = null, sscc = null, internalReference = null;
        DateOnly? expiry = null, production = null;
        decimal? quantity = null;

        var position = 0;

        while (position < input.Length)
        {
            if (input[position] == GroupSeparator)
            {
                position++;
                continue;
            }

            if (position + 2 > input.Length)
            {
                unrecognised.Add(input[position..]);
                break;
            }

            var ai = input.Substring(position, 2);
            position += 2;

            if (FixedLengthAis.TryGetValue(ai, out var fixedLength))
            {
                if (position + fixedLength > input.Length)
                {
                    // Truncated: report what is left rather than reading past the end.
                    unrecognised.Add(ai + input[position..]);
                    break;
                }

                var value = input.Substring(position, fixedLength);
                position += fixedLength;

                switch (ai)
                {
                    case "00":
                        sscc = value;
                        break;
                    case "01":
                        gtin = value;
                        break;
                    case "17":
                    case "15":
                        expiry = ParseGs1Date(value) ?? expiry;
                        break;
                    case "11":
                        production = ParseGs1Date(value);
                        break;
                    default:
                        unrecognised.Add(ai + value);
                        break;
                }

                continue;
            }

            if (VariableLengthAis.TryGetValue(ai, out var maxLength))
            {
                // Runs to the separator, the maximum length, or the end -- whichever comes first.
                var separatorIndex = input.IndexOf(GroupSeparator, position);
                var end = separatorIndex >= 0 ? separatorIndex : input.Length;
                end = Math.Min(end, position + maxLength);

                var value = input[position..end];
                position = end;

                switch (ai)
                {
                    case "10":
                        lot = value;
                        break;
                    case "21":
                        serial = value;
                        break;
                    case "30":
                        quantity = decimal.TryParse(value, out var parsed) ? parsed : null;
                        break;
                    case "91":
                        internalReference = value;
                        break;
                }

                continue;
            }

            // Unknown AI: its length is unknowable, so consume to the next separator and report it
            // rather than guessing and mis-slicing everything after it.
            var nextSeparator = input.IndexOf(GroupSeparator, position);
            var segmentEnd = nextSeparator >= 0 ? nextSeparator : input.Length;
            unrecognised.Add(ai + input[position..segmentEnd]);
            position = segmentEnd;
        }

        return new Gs1ParseResult(gtin, lot, expiry, production, serial, quantity, unrecognised, sscc, internalReference);
    }

    /// <summary>
    /// GS1 dates are YYMMDD. A day of "00" means "end of that month", which is common on drug packaging
    /// and must not be read as an invalid date. The century window follows the GS1 rule: 51 years back,
    /// 49 forward.
    /// </summary>
    private static DateOnly? ParseGs1Date(string value)
    {
        if (value.Length != 6 || !int.TryParse(value, out _))
            return null;

        if (!int.TryParse(value[..2], out var yy)
            || !int.TryParse(value.Substring(2, 2), out var month)
            || !int.TryParse(value[4..], out var day))
        {
            return null;
        }

        if (month is < 1 or > 12)
            return null;

        var currentYear = DateTime.UtcNow.Year;
        var century = currentYear - currentYear % 100;
        var year = century + yy;

        if (year - currentYear > 49)
            year -= 100;
        else if (currentYear - year > 50)
            year += 100;

        if (day == 0)
            return new DateOnly(year, month, DateTime.DaysInMonth(year, month));

        return day <= DateTime.DaysInMonth(year, month) ? new DateOnly(year, month, day) : null;
    }
}
