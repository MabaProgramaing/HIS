using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class ExposureFollowUpTestTests
{
    private static readonly DateOnly TestDate = new(2026, 2, 8);

    [Fact]
    public void Create_Valid_IsPending()
    {
        var test = CreateValidTest();

        Assert.True(test.IsPending);
        Assert.Null(test.Result);
    }

    [Fact]
    public void Create_WithEmptyTestType_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ExposureFollowUpTest.Create(Guid.NewGuid(), " ", TestDate, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordResult_Valid_ClearsIsPending()
    {
        var test = CreateValidTest();

        test.RecordResult("Non-reactive");

        Assert.False(test.IsPending);
        Assert.Equal("Non-reactive", test.Result);
    }

    [Fact]
    public void RecordResult_WhenAlreadyRecorded_Throws()
    {
        var test = CreateValidTest();
        test.RecordResult("Non-reactive");

        Assert.Throws<InvalidOperationException>(() => test.RecordResult("Reactive"));
    }

    private static ExposureFollowUpTest CreateValidTest() =>
        ExposureFollowUpTest.Create(Guid.NewGuid(), "HIV Baseline", TestDate, "Drawn at 6-week mark", DateTimeOffset.UtcNow);
}
