using System.Globalization;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Which EPC scheme a tag's identifier follows (EPC Tag Data Standard).</summary>
public enum EpcScheme
{
    /// <summary>Header 0x30 — a GTIN plus a per-unit serial. What is on a cased pharmaceutical.</summary>
    Sgtin96 = 1,

    /// <summary>Header 0x31 — an SSCC. What is on a pallet.</summary>
    Sscc96 = 2,

    /// <summary>
    /// A tag whose header we do not decode. Stored verbatim and matched literally, which is honest;
    /// guessing a partition table for a scheme we have not implemented would invent a GTIN.
    /// </summary>
    Unknown = 99,
}

/// <summary>What an EPC decoded to. Which fields are populated depends on <see cref="Scheme"/>.</summary>
public sealed record EpcDecodeResult(EpcScheme Scheme, string? Gtin, string? Serial, string? Sscc)
{
    public static EpcDecodeResult Unknown() => new(EpcScheme.Unknown, null, null, null);
}

/// <summary>
/// Decodes the 96-bit EPC identifiers carried on RFID tags (EPC Tag Data Standard §14).
///
/// An RFID read gives you 24 hex characters and nothing else. Storing that string and stopping is
/// what makes RFID useless in a hospital: the tag on the box says which product and which unit it is,
/// but only if the bits are unpacked, and matching the hex literally means a tag can only ever be
/// recognised by a system that has seen that exact tag before.
///
/// <b>Why the bit-level work is unavoidable.</b> An SGTIN-96 does not contain a GTIN. It contains a
/// company prefix and an item reference split at a boundary named by a three-bit partition field, and
/// the GTIN has to be rebuilt from them digit by digit with a check digit computed at the end. Get
/// the partition table wrong and you produce a valid-looking GTIN for the wrong product — which is
/// why <see cref="EpcScheme.Unknown"/> exists: an undecodable header is reported as undecodable
/// rather than approximated.
/// </summary>
public static class EpcDecoder
{
    /// <summary>SGTIN partition → (company-prefix bits, company-prefix digits). Item reference takes the rest of 44.</summary>
    private static readonly (int Bits, int Digits)[] SgtinPartitions =
    [
        (40, 12), (37, 11), (34, 10), (30, 9), (27, 8), (24, 7), (20, 6),
    ];

    /// <summary>SSCC partition → (company-prefix bits, company-prefix digits). Serial reference takes the rest of 58.</summary>
    private static readonly (int Bits, int Digits)[] SsccPartitions =
    [
        (40, 12), (37, 11), (34, 10), (30, 9), (27, 8), (24, 7), (20, 6),
    ];

    private const int SgtinTotalBits = 44;
    private const int SgtinTotalDigits = 13;
    private const int SsccTotalBits = 58;
    private const int SsccTotalDigits = 17;

    /// <summary>Normalises an EPC to the uppercase, unspaced hex form everything else compares against.</summary>
    public static string? Normalise(string? epc)
    {
        if (string.IsNullOrWhiteSpace(epc))
            return null;

        var cleaned = epc.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();

        if (cleaned.StartsWith("URN:", StringComparison.Ordinal))
            return cleaned;

        if (cleaned.StartsWith("0X", StringComparison.Ordinal))
            cleaned = cleaned[2..];

        return cleaned.Length > 0 && cleaned.All(Uri.IsHexDigit) ? cleaned : null;
    }

    public static EpcDecodeResult Decode(string? epc)
    {
        var hex = Normalise(epc);

        // A 96-bit EPC is exactly 24 hex characters. Anything else is a scheme of another width or
        // not an EPC at all, and either way this decoder has nothing to say about it.
        if (hex is null || hex.Length != 24 || !hex.All(Uri.IsHexDigit))
            return EpcDecodeResult.Unknown();

        var bits = ToBits(hex);
        var header = ReadBits(bits, 0, 8);

        return header switch
        {
            0x30 => DecodeSgtin96(bits),
            0x31 => DecodeSscc96(bits),
            _ => EpcDecodeResult.Unknown(),
        };
    }

    private static EpcDecodeResult DecodeSgtin96(bool[] bits)
    {
        var partition = (int)ReadBits(bits, 11, 3);

        if (partition >= SgtinPartitions.Length)
            return EpcDecodeResult.Unknown();

        var (prefixBits, prefixDigits) = SgtinPartitions[partition];
        var referenceBits = SgtinTotalBits - prefixBits;
        var referenceDigits = SgtinTotalDigits - prefixDigits;

        var companyPrefix = ReadBits(bits, 14, prefixBits).ToString(CultureInfo.InvariantCulture).PadLeft(prefixDigits, '0');
        var itemReference = ReadBits(bits, 14 + prefixBits, referenceBits).ToString(CultureInfo.InvariantCulture).PadLeft(referenceDigits, '0');
        var serial = ReadBits(bits, 58, 38).ToString(CultureInfo.InvariantCulture);

        // A value too wide for its digit allowance is a corrupt read, not a very large company prefix.
        if (companyPrefix.Length != prefixDigits || itemReference.Length != referenceDigits)
            return EpcDecodeResult.Unknown();

        // The GTIN's indicator digit is carried as the leading digit of the item reference, not
        // alongside it -- the single easiest thing to get wrong here, and it silently shifts every
        // digit of the resulting GTIN.
        var body = itemReference[..1] + companyPrefix + itemReference[1..];
        var gtin = body + Gs1CheckDigit.Compute(body).ToString(CultureInfo.InvariantCulture);

        return new EpcDecodeResult(EpcScheme.Sgtin96, gtin, serial, null);
    }

    private static EpcDecodeResult DecodeSscc96(bool[] bits)
    {
        var partition = (int)ReadBits(bits, 11, 3);

        if (partition >= SsccPartitions.Length)
            return EpcDecodeResult.Unknown();

        var (prefixBits, prefixDigits) = SsccPartitions[partition];
        var referenceBits = SsccTotalBits - prefixBits;
        var referenceDigits = SsccTotalDigits - prefixDigits;

        var companyPrefix = ReadBits(bits, 14, prefixBits).ToString(CultureInfo.InvariantCulture).PadLeft(prefixDigits, '0');
        var serialReference = ReadBits(bits, 14 + prefixBits, referenceBits).ToString(CultureInfo.InvariantCulture).PadLeft(referenceDigits, '0');

        if (companyPrefix.Length != prefixDigits || serialReference.Length != referenceDigits)
            return EpcDecodeResult.Unknown();

        // As with SGTIN, the extension digit rides at the front of the serial reference.
        var body = serialReference[..1] + companyPrefix + serialReference[1..];
        var sscc = body + Gs1CheckDigit.Compute(body).ToString(CultureInfo.InvariantCulture);

        return new EpcDecodeResult(EpcScheme.Sscc96, null, null, sscc);
    }

    private static bool[] ToBits(string hex)
    {
        var bits = new bool[hex.Length * 4];

        for (var i = 0; i < hex.Length; i++)
        {
            var nibble = Convert.ToInt32(hex[i].ToString(), 16);

            for (var b = 0; b < 4; b++)
                bits[(i * 4) + b] = (nibble & (1 << (3 - b))) != 0;
        }

        return bits;
    }

    private static ulong ReadBits(bool[] bits, int offset, int length)
    {
        ulong value = 0;

        for (var i = 0; i < length; i++)
            value = (value << 1) | (bits[offset + i] ? 1UL : 0UL);

        return value;
    }
}
