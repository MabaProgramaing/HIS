using GreenLand.Application.Common.Services;

namespace GreenLand.Application.Tests.Common.Services;

public class SensitiveDataMaskerTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void MaskExceptLast_NullOrEmpty_ReturnsUnchanged(string? value)
    {
        Assert.Equal(value, SensitiveDataMasker.MaskExceptLast(value));
    }

    [Fact]
    public void MaskExceptLast_LongerThanVisibleChars_KeepsOnlyLastFour()
    {
        var result = SensitiveDataMasker.MaskExceptLast("29912345671234");

        Assert.Equal("**********1234", result);
    }

    [Theory]
    [InlineData("1234", "****")]
    [InlineData("12", "**")]
    public void MaskExceptLast_ShorterThanOrEqualToVisibleChars_MasksEntirely(string value, string expected)
    {
        Assert.Equal(expected, SensitiveDataMasker.MaskExceptLast(value));
    }

    [Fact]
    public void MaskExceptLast_CustomVisibleChars_HonorsOverride()
    {
        var result = SensitiveDataMasker.MaskExceptLast("AE070331234567890123456", visibleChars: 6);

        Assert.EndsWith("123456", result);
        Assert.StartsWith(new string('*', 17), result);
    }
}
