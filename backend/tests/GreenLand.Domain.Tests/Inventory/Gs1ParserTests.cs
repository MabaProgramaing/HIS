using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Inventory;

/// <summary>
/// The GS1 parser is where a scan stops being a string and starts being an item, a batch and an
/// expiry (spec §26). Its failure modes are quiet — a mis-sliced variable-length field reads a lot
/// number as part of a date and nothing looks wrong — so the cases below pin the slicing rules
/// explicitly.
/// </summary>
public class Gs1ParserTests
{
    private const char Gs = (char)0x1D;

    [Fact]
    public void Parses_gtin_expiry_and_lot_from_a_typical_drug_carton()
    {
        // (01) GTIN, (17) expiry 2027-03-31, (10) lot terminated by the separator.
        var result = Gs1Parser.Parse($"010761234567890117270331 10ABC123{Gs}".Replace(" ", ""));

        Assert.Equal("07612345678901", result.Gtin);
        Assert.Equal(new DateOnly(2027, 3, 31), result.ExpiryDate);
        Assert.Equal("ABC123", result.LotNumber);
        Assert.Empty(result.UnrecognisedSegments);
    }

    [Fact]
    public void Reads_a_variable_length_lot_that_runs_to_the_end_of_the_string()
    {
        var result = Gs1Parser.Parse("0107612345678901" + "10LOT-2026-07");

        Assert.Equal("07612345678901", result.Gtin);
        Assert.Equal("LOT-2026-07", result.LotNumber);
    }

    [Fact]
    public void Stops_a_variable_length_lot_at_the_separator_rather_than_swallowing_what_follows()
    {
        // Without honouring the separator, the lot would swallow "17270331" and the expiry would be lost.
        var result = Gs1Parser.Parse($"010761234567890110LOT9{Gs}17270331");

        Assert.Equal("LOT9", result.LotNumber);
        Assert.Equal(new DateOnly(2027, 3, 31), result.ExpiryDate);
    }

    [Fact]
    public void Reads_a_fixed_length_field_that_runs_straight_into_the_next_one()
    {
        // Fixed-length AIs need no separator: (17) is exactly six digits, then (01) begins.
        var result = Gs1Parser.Parse("172703310107612345678901");

        Assert.Equal(new DateOnly(2027, 3, 31), result.ExpiryDate);
        Assert.Equal("07612345678901", result.Gtin);
    }

    [Fact]
    public void Treats_day_zero_as_the_end_of_that_month()
    {
        // "00" is standard on drug packaging and means end-of-month, not an invalid date.
        var result = Gs1Parser.Parse("17270200");

        Assert.Equal(new DateOnly(2027, 2, 28), result.ExpiryDate);
    }

    [Fact]
    public void Treats_day_zero_in_a_leap_february_as_the_29th()
    {
        var result = Gs1Parser.Parse("17280200");

        Assert.Equal(new DateOnly(2028, 2, 29), result.ExpiryDate);
    }

    [Fact]
    public void Rejects_an_impossible_month()
    {
        var result = Gs1Parser.Parse("17271301");

        Assert.Null(result.ExpiryDate);
    }

    [Fact]
    public void Rejects_a_day_that_does_not_exist_in_that_month()
    {
        var result = Gs1Parser.Parse("17270231");

        Assert.Null(result.ExpiryDate);
    }

    [Fact]
    public void Reads_a_serial_number()
    {
        var result = Gs1Parser.Parse($"010761234567890121SER-9911{Gs}");

        Assert.Equal("SER-9911", result.SerialNumber);
    }

    [Fact]
    public void Strips_a_leading_symbology_identifier()
    {
        var result = Gs1Parser.Parse("]d20107612345678901");

        Assert.Equal("07612345678901", result.Gtin);
    }

    [Fact]
    public void Accepts_the_textual_separator_conventions_scanners_emit()
    {
        var result = Gs1Parser.Parse("010761234567890110LOT9<GS>17270331");

        Assert.Equal("LOT9", result.LotNumber);
        Assert.Equal(new DateOnly(2027, 3, 31), result.ExpiryDate);
    }

    [Fact]
    public void Reports_an_unknown_application_identifier_rather_than_dropping_it()
    {
        // 99 is not decoded; reporting it makes a half-read code visible instead of silently partial.
        var result = Gs1Parser.Parse($"010761234567890199SOMETHING{Gs}10LOT9");

        Assert.Equal("07612345678901", result.Gtin);
        Assert.Equal("LOT9", result.LotNumber);
        Assert.Contains("99SOMETHING", result.UnrecognisedSegments);
    }

    [Fact]
    public void Reports_a_truncated_fixed_length_field_instead_of_reading_past_the_end()
    {
        var result = Gs1Parser.Parse("0107612");

        Assert.Null(result.Gtin);
        Assert.NotEmpty(result.UnrecognisedSegments);
    }

    [Fact]
    public void Returns_nothing_for_an_empty_scan()
    {
        var result = Gs1Parser.Parse("");

        Assert.False(result.HasAnything);
        Assert.Null(result.Gtin);
    }

    [Fact]
    public void Returns_nothing_useful_for_a_plain_product_code()
    {
        // A bare EAN-13 has no application identifiers; the caller falls back to a plain lookup.
        var result = Gs1Parser.Parse("5901234123457");

        Assert.Null(result.Gtin);
        Assert.Null(result.LotNumber);
    }

    [Fact]
    public void Reads_a_variable_count()
    {
        var result = Gs1Parser.Parse($"01076123456789013024{Gs}");

        Assert.Equal(24m, result.Quantity);
    }

    [Fact]
    public void Reads_production_date_separately_from_expiry()
    {
        var result = Gs1Parser.Parse("112601011727033" + "1");

        Assert.Equal(new DateOnly(2026, 1, 1), result.ProductionDate);
        Assert.Equal(new DateOnly(2027, 3, 31), result.ExpiryDate);
    }

    [Fact]
    public void Treats_best_before_as_an_expiry_when_no_expiry_is_present()
    {
        var result = Gs1Parser.Parse("15270331");

        Assert.Equal(new DateOnly(2027, 3, 31), result.ExpiryDate);
    }

    // ---- SSCC (AI 00) --------------------------------------------------------------------------

    /// <summary>
    /// AI 00 was decoded and then thrown away into UnrecognisedSegments, which made every pallet
    /// label look like a partly-unreadable code. It is the identifier a whole shipment travels
    /// under, and without it an advance-ship notice cannot be matched to what arrived on the dock.
    /// </summary>
    [Fact]
    public void Parses_an_sscc_from_a_pallet_label()
    {
        var result = Gs1Parser.Parse("00340123451111111111");

        Assert.Equal("340123451111111111", result.Sscc);
        Assert.Empty(result.UnrecognisedSegments);
    }

    /// <summary>
    /// An SSCC with no GTIN is the logistics wrapper, not a product. Resolving it as a failed item
    /// lookup is the wrong answer to the right scan.
    /// </summary>
    [Fact]
    public void An_sscc_without_a_gtin_is_a_logistics_unit()
    {
        var result = Gs1Parser.Parse("00340123451111111111");

        Assert.True(result.IsLogisticsUnit);
        Assert.True(result.HasAnything);
    }

    [Fact]
    public void A_mixed_label_carrying_both_is_not_a_logistics_unit()
    {
        var result = Gs1Parser.Parse("00340123451111111111" + "0107612345678901");

        Assert.Equal("340123451111111111", result.Sscc);
        Assert.Equal("07612345678901", result.Gtin);
        Assert.False(result.IsLogisticsUnit);
    }

    [Fact]
    public void A_label_with_no_sscc_reports_none()
    {
        var result = Gs1Parser.Parse("0107612345678901");

        Assert.Null(result.Sscc);
        Assert.False(result.IsLogisticsUnit);
    }
}
