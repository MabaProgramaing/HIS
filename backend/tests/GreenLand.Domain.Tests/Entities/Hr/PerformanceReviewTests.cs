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

        Assert.Equal(PerformanceReviewStatus.SelfReview, review.Status);
    }

    [Fact]
    public void SubmitSelfAssessment_FromSelfReview_Succeeds()
    {
        var review = CreateValidReview();
        review.Start();

        review.SubmitSelfAssessment(4, 4, 3, 5, "My own view", DateTimeOffset.UtcNow);

        Assert.Equal(PerformanceReviewStatus.InProgress, review.Status);
        Assert.Equal(4, review.SelfGoalsScore);
        Assert.Equal(4, review.SelfCompetenciesScore);
        Assert.Equal(3, review.SelfBehaviorScore);
        Assert.Equal(5, review.SelfAttendanceScore);
        Assert.Equal("My own view", review.SelfAssessmentComments);
        Assert.False(review.SelfAssessmentSkipped);
        Assert.NotNull(review.SelfAssessmentSubmittedAt);
    }

    [Fact]
    public void SubmitSelfAssessment_WhenNotAwaitingSelfReview_Throws()
    {
        var review = CreateValidReview();

        Assert.Throws<InvalidOperationException>(() => review.SubmitSelfAssessment(4, 4, 4, 4, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void SubmitSelfAssessment_WithOutOfRangeScore_Throws()
    {
        var review = CreateValidReview();
        review.Start();

        Assert.Throws<ArgumentException>(() => review.SubmitSelfAssessment(6, 4, 4, 4, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void SkipSelfAssessment_FromSelfReview_Succeeds()
    {
        var review = CreateValidReview();
        review.Start();

        review.SkipSelfAssessment();

        Assert.Equal(PerformanceReviewStatus.InProgress, review.Status);
        Assert.True(review.SelfAssessmentSkipped);
        Assert.Null(review.SelfGoalsScore);
    }

    [Fact]
    public void SkipSelfAssessment_WhenNotAwaitingSelfReview_Throws()
    {
        var review = CreateValidReview();

        Assert.Throws<InvalidOperationException>(() => review.SkipSelfAssessment());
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
        review.SkipSelfAssessment();

        Assert.Throws<ArgumentException>(() => review.RecordScores(6, 4, 4, 4, null));
    }

    [Fact]
    public void Submit_WithoutAllScoresRecorded_Throws()
    {
        var review = CreateValidReview();
        review.Start();
        review.SkipSelfAssessment();

        Assert.Throws<InvalidOperationException>(() => review.Submit(40, 30, 20, 10, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Submit_ComputesWeightedOverallScoreAndMovesToCalibration()
    {
        var review = CreateValidReview();
        review.Start();
        review.SkipSelfAssessment();
        review.RecordScores(5, 4, 3, 2, "Strong year");

        review.Submit(40, 30, 20, 10, DateTimeOffset.UtcNow);

        // (5*40 + 4*30 + 3*20 + 2*10) / 100 = (200+120+60+20)/100 = 4.00
        Assert.Equal(4.00m, review.OverallScore);
        Assert.Equal(PerformanceReviewStatus.Calibration, review.Status);
    }

    [Fact]
    public void Submit_WhenNotInProgress_Throws()
    {
        var review = CreateValidReview();

        Assert.Throws<InvalidOperationException>(() => review.Submit(40, 30, 20, 10, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void CompleteCalibration_FromCalibration_Succeeds()
    {
        var review = CreateValidReview();
        review.Start();
        review.SkipSelfAssessment();
        review.RecordScores(5, 5, 5, 5, null);
        review.Submit(40, 30, 20, 10, DateTimeOffset.UtcNow);

        review.CompleteCalibration(DateTimeOffset.UtcNow);

        Assert.Equal(PerformanceReviewStatus.Submitted, review.Status);
        Assert.NotNull(review.CalibrationCompletedAt);
    }

    [Fact]
    public void CompleteCalibration_WhenNotAwaitingCalibration_Throws()
    {
        var review = CreateValidReview();

        Assert.Throws<InvalidOperationException>(() => review.CompleteCalibration(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Acknowledge_FromSubmitted_Succeeds()
    {
        var review = CreateValidReview();
        review.Start();
        review.SkipSelfAssessment();
        review.RecordScores(5, 5, 5, 5, null);
        review.Submit(40, 30, 20, 10, DateTimeOffset.UtcNow);
        review.CompleteCalibration(DateTimeOffset.UtcNow);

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
