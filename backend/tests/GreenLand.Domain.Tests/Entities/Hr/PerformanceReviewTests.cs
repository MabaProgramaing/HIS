using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PerformanceReviewTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);
    private static readonly DateOnly End = new(2026, 12, 31);

    [Fact]
    public void Create_WithPeriodEndBeforeStart_Throws()
    {
        Assert.Throws<ArgumentException>(() => PerformanceReview.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PerformanceReviewType.Annual, End, Start));
    }

    [Fact]
    public void Start_FromDraft_Succeeds()
    {
        var review = CreateValidReview();

        review.Start();

        Assert.Equal(PerformanceReviewStatus.InProgress, review.Status);
    }

    [Fact]
    public void RecordScores_WhenNotInProgress_Throws()
    {
        var review = CreateValidReview();

        Assert.Throws<InvalidOperationException>(() => review.RecordScores(4, 4, 4, 4, null));
    }

    [Fact]
    public void RecordScores_WithOutOfRangeScore_Throws()
    {
        var review = CreateValidReview();
        review.Start();

        Assert.Throws<ArgumentException>(() => review.RecordScores(6, 4, 4, 4, null));
    }

    [Fact]
    public void Submit_WithoutAllScoresRecorded_Throws()
    {
        var review = CreateValidReview();
        review.Start();

        Assert.Throws<InvalidOperationException>(() => review.Submit(40, 30, 20, 10, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Submit_ComputesWeightedOverallScore()
    {
        var review = CreateValidReview();
        review.Start();
        review.RecordScores(5, 4, 3, 2, "Strong year");

        review.Submit(40, 30, 20, 10, DateTimeOffset.UtcNow);

        // (5*40 + 4*30 + 3*20 + 2*10) / 100 = (200+120+60+20)/100 = 4.00
        Assert.Equal(4.00m, review.OverallScore);
        Assert.Equal(PerformanceReviewStatus.Submitted, review.Status);
    }

    [Fact]
    public void Submit_WhenNotInProgress_Throws()
    {
        var review = CreateValidReview();

        Assert.Throws<InvalidOperationException>(() => review.Submit(40, 30, 20, 10, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Acknowledge_FromSubmitted_Succeeds()
    {
        var review = CreateValidReview();
        review.Start();
        review.RecordScores(5, 5, 5, 5, null);
        review.Submit(40, 30, 20, 10, DateTimeOffset.UtcNow);

        review.Acknowledge("Agreed", DateTimeOffset.UtcNow);

        Assert.Equal(PerformanceReviewStatus.Acknowledged, review.Status);
    }

    [Fact]
    public void Acknowledge_WhenNotSubmitted_Throws()
    {
        var review = CreateValidReview();

        Assert.Throws<InvalidOperationException>(() => review.Acknowledge(null, DateTimeOffset.UtcNow));
    }

    private static PerformanceReview CreateValidReview() => PerformanceReview.Create(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PerformanceReviewType.Annual, Start, End);
}
