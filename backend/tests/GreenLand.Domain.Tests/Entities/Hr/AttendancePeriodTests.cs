using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class AttendancePeriodTests
{
    private static readonly DateOnly PeriodStart = new(2026, 3, 1);
    private static readonly DateOnly PeriodEnd = new(2026, 3, 31);

    [Fact]
    public void Create_SetsOpenStatus()
    {
        var period = AttendancePeriod.Create(Guid.NewGuid(), PeriodStart, PeriodEnd);

        Assert.Equal(AttendancePeriodStatus.Open, period.Status);
    }

    [Fact]
    public void Create_WithEndBeforeStart_Throws()
    {
        Assert.Throws<ArgumentException>(() => AttendancePeriod.Create(Guid.NewGuid(), PeriodEnd, PeriodStart));
    }

    [Fact]
    public void SubmitForReview_WhenOpen_SetsReviewAndTimestamp()
    {
        var period = AttendancePeriod.Create(Guid.NewGuid(), PeriodStart, PeriodEnd);
        var reviewStartedAt = DateTimeOffset.UtcNow;

        period.SubmitForReview(reviewStartedAt);

        Assert.Equal(AttendancePeriodStatus.Review, period.Status);
        Assert.Equal(reviewStartedAt, period.ReviewStartedAt);
    }

    [Fact]
    public void SubmitForReview_WhenNotOpen_Throws()
    {
        var period = AttendancePeriod.Create(Guid.NewGuid(), PeriodStart, PeriodEnd);
        period.SubmitForReview(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => period.SubmitForReview(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_WhenUnderReview_SetsClosedAndTimestamp()
    {
        var period = AttendancePeriod.Create(Guid.NewGuid(), PeriodStart, PeriodEnd);
        period.SubmitForReview(DateTimeOffset.UtcNow);
        var closedAt = DateTimeOffset.UtcNow;

        period.Close(closedAt);

        Assert.Equal(AttendancePeriodStatus.Closed, period.Status);
        Assert.Equal(closedAt, period.ClosedAt);
    }

    [Fact]
    public void Close_WhenOpen_Throws()
    {
        var period = AttendancePeriod.Create(Guid.NewGuid(), PeriodStart, PeriodEnd);

        Assert.Throws<InvalidOperationException>(() => period.Close(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void MarkExported_WhenClosed_SetsExportedAndTimestamp()
    {
        var period = AttendancePeriod.Create(Guid.NewGuid(), PeriodStart, PeriodEnd);
        period.SubmitForReview(DateTimeOffset.UtcNow);
        period.Close(DateTimeOffset.UtcNow);
        var exportedAt = DateTimeOffset.UtcNow;

        period.MarkExported(exportedAt);

        Assert.Equal(AttendancePeriodStatus.Exported, period.Status);
        Assert.Equal(exportedAt, period.ExportedAt);
    }

    [Fact]
    public void MarkExported_WhenNotClosed_Throws()
    {
        var period = AttendancePeriod.Create(Guid.NewGuid(), PeriodStart, PeriodEnd);

        Assert.Throws<InvalidOperationException>(() => period.MarkExported(DateTimeOffset.UtcNow));
    }
}
