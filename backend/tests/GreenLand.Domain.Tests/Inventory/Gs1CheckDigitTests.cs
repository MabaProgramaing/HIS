using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Inventory;

/// <summary>
/// The GS1 modulo-10 check digit and GTIN normalisation.
///
/// The tests that matter here are the negative ones. A check-digit routine that accepts everything
/// passes every "a valid GTIN is valid" test ever written, and is worth precisely nothing — the whole
/// point of the digit is to reject the transposition a human just made.
/// </summary>
public class Gs1CheckDigitTests
{
    [Theory]
    // Real published GS1 examples, one of each permitted length.
    [InlineData("07612345678900")] // GTIN-14
    [InlineData("5901234123457")]  // EAN-13
    [InlineData("614141000036")]   // UPC-A
    [InlineData("40170725")]       // EAN-8
    [InlineData("340123451111111111")] // SSCC-18
    public void AValidKey_PassesItsCheckDigit(string key) => Assert.True(Gs1CheckDigit.IsValid(key));

    /// <summary>
    /// A single transposed pair — the commonest keying error there is, and the one the check digit
    /// exists to catch. 5901234123457 with the middle two digits swapped.
    /// </summary>
    [Fact]
    public void ATransposedPair_FailsTheCheckDigit() => Assert.False(Gs1CheckDigit.IsValid("5901234213457"));

    [Theory]
    [InlineData("5901234123456")] // last digit wrong
    [InlineData("590123412345")]  // not a permitted length
    [InlineData("59012341234A7")] // not digits
    [InlineData("")]
    [InlineData(null)]
    public void AnInvalidKey_IsRejected(string? key) => Assert.False(Gs1CheckDigit.IsValid(key));

    /// <summary>
    /// Weights alternate from the right, not the left. An implementation that starts from the left
    /// gets even-length keys right and odd-length keys wrong, so an EAN-13 case is the one that
    /// distinguishes them — a GTIN-14-only suite would pass with the bug in place.
    /// </summary>
    [Fact]
    public void TheCheckDigit_IsWeightedFromTheRight()
    {
        Assert.Equal(7, Gs1CheckDigit.Compute("590123412345"));  // odd body, EAN-13
        Assert.Equal(0, Gs1CheckDigit.Compute("0761234567890")); // even body, GTIN-14
    }

    /// <summary>
    /// The reason normalisation exists: the unit label, the catalogue and the American supplier print
    /// the same product three different ways, and a system that stores them literally cannot tell
    /// they are one product.
    /// </summary>
    [Fact]
    public void TheSameProduct_NormalisesToOneKeyWhicheverFormWasScanned()
    {
        Assert.Equal(
            Gs1CheckDigit.NormaliseGtin("5901234123457"),
            Gs1CheckDigit.NormaliseGtin("05901234123457"));
    }

    [Fact]
    public void NormaliseGtin_PadsToFourteen()
    {
        Assert.Equal("05901234123457", Gs1CheckDigit.NormaliseGtin("5901234123457"));
        Assert.Equal("00614141000036", Gs1CheckDigit.NormaliseGtin("614141000036"));
        Assert.Equal("00000040170725", Gs1CheckDigit.NormaliseGtin("40170725"));
    }

    /// <summary>
    /// An SSCC is eighteen digits and a valid GS1 key, but it is not a product. Padding it into the
    /// GTIN column would turn a pallet identifier into a product identifier without any error.
    /// </summary>
    [Fact]
    public void AnSscc_IsNotAGtin()
    {
        Assert.True(Gs1CheckDigit.IsValid("340123451111111111"));
        Assert.Null(Gs1CheckDigit.NormaliseGtin("340123451111111111"));
    }

    [Fact]
    public void NormaliseGtin_RejectsAFailedCheckDigit() => Assert.Null(Gs1CheckDigit.NormaliseGtin("5901234123456"));

    /// <summary>
    /// Equivalent forms are the ones reachable by dropping leading zeros — never by trimming a
    /// significant digit, which would produce a different, real product code and resolve a scan to
    /// the wrong item.
    /// </summary>
    [Fact]
    public void EquivalentForms_OnlyDropLeadingZeros()
    {
        var forms = Gs1CheckDigit.EquivalentForms("05901234123457");

        Assert.Contains("05901234123457", forms);
        Assert.Contains("5901234123457", forms);
        Assert.DoesNotContain("901234123457", forms);
    }

    [Fact]
    public void EquivalentForms_OfAGtinWithNoPadding_IsJustItself()
    {
        var forms = Gs1CheckDigit.EquivalentForms("17612345678907");

        Assert.Equal(["17612345678907"], forms);
    }

    [Fact]
    public void EquivalentForms_OfSomethingInvalid_IsEmpty() =>
        Assert.Empty(Gs1CheckDigit.EquivalentForms("nonsense"));
}
