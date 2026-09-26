using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Inventory;

/// <summary>
/// Decoding the 96-bit EPCs that come off RFID tags.
///
/// The vectors below are the published GS1 examples, not values produced by this decoder — a test
/// written from the implementation's own output proves the implementation is self-consistent and
/// nothing else, which for a bit-packing routine is worth nothing at all.
/// </summary>
public class EpcDecoderTests
{
    /// <summary>
    /// The canonical GS1 example: urn:epc:tag:sgtin-96:3.0614141.812345.6789.
    ///
    /// Note what the decoder has to get right to produce this. There is no GTIN in the tag — there is a
    /// company prefix and an item reference, split at a boundary named by a three-bit partition field,
    /// and the indicator digit rides at the front of the item reference rather than beside it. Shift
    /// that by one and you get a valid-looking GTIN for a different product.
    /// </summary>
    [Fact]
    public void Decodes_the_published_sgtin96_example()
    {
        var result = EpcDecoder.Decode("3074257BF7194E4000001A85");

        Assert.Equal(EpcScheme.Sgtin96, result.Scheme);
        Assert.Equal("80614141123458", result.Gtin);
        Assert.Equal("6789", result.Serial);
        Assert.Null(result.Sscc);
    }

    /// <summary>The GTIN it rebuilds has to survive its own check digit, or it is not a GTIN.</summary>
    [Fact]
    public void The_rebuilt_gtin_passes_its_check_digit()
    {
        var result = EpcDecoder.Decode("3074257BF7194E4000001A85");

        Assert.True(Gs1CheckDigit.IsValid(result.Gtin));
    }

    [Fact]
    public void Decodes_an_sgtin96_with_a_different_company_prefix()
    {
        var result = EpcDecoder.Decode("30340789000C0E400000162E");

        Assert.Equal(EpcScheme.Sgtin96, result.Scheme);
        Assert.Equal("00123456123458", result.Gtin);
        Assert.Equal("5678", result.Serial);
    }

    /// <summary>urn:epc:tag:sscc-96:3.0614141.1234567890 — the pallet, not the product.</summary>
    [Fact]
    public void Decodes_an_sscc96_pallet_tag()
    {
        var result = EpcDecoder.Decode("3174257BF4499602D2000000");

        Assert.Equal(EpcScheme.Sscc96, result.Scheme);
        Assert.Equal("106141412345678908", result.Sscc);
        Assert.Null(result.Gtin);
        Assert.True(Gs1CheckDigit.IsValid(result.Sscc));
    }

    /// <summary>
    /// A header this decoder does not implement is reported as undecodable, not approximated. Guessing
    /// a partition table for an unimplemented scheme is how you invent a GTIN for the wrong product.
    /// </summary>
    [Fact]
    public void An_unimplemented_scheme_decodes_to_unknown()
    {
        // 0x35 is GIAI-96 -- a real scheme, deliberately not decoded here.
        var result = EpcDecoder.Decode("3574257BF7194E4000001A85");

        Assert.Equal(EpcScheme.Unknown, result.Scheme);
        Assert.Null(result.Gtin);
        Assert.Null(result.Sscc);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("not hex at all")]
    [InlineData("3074257BF7194E4000001A")]   // 88 bits, not 96
    [InlineData("3074257BF7194E4000001A8599")] // 104 bits
    public void Anything_that_is_not_a_96_bit_epc_decodes_to_unknown(string? epc) =>
        Assert.Equal(EpcScheme.Unknown, EpcDecoder.Decode(epc).Scheme);

    [Theory]
    [InlineData("3074257bf7194e4000001a85", "3074257BF7194E4000001A85")]
    [InlineData("0x3074257BF7194E4000001A85", "3074257BF7194E4000001A85")]
    [InlineData("  3074257B F7194E40 00001A85  ", "3074257BF7194E4000001A85")]
    public void Normalise_accepts_the_forms_readers_actually_emit(string raw, string expected) =>
        Assert.Equal(expected, EpcDecoder.Normalise(raw));

    [Fact]
    public void Normalise_rejects_something_that_is_not_hexadecimal() =>
        Assert.Null(EpcDecoder.Normalise("ZZZZ"));

    /// <summary>
    /// A partition value above 6 has no entry in the table. Reading past the end of it would either
    /// throw at a reader endpoint or, worse, wrap onto a neighbouring row and produce a plausible GTIN.
    /// </summary>
    [Fact]
    public void An_out_of_range_partition_decodes_to_unknown()
    {
        // Header 0x30, filter 0, partition 7 -- bits 11-13 set, which no partition table has a row for.
        var result = EpcDecoder.Decode("301C00000000000000000000");

        Assert.Equal(EpcScheme.Unknown, result.Scheme);
    }
}
