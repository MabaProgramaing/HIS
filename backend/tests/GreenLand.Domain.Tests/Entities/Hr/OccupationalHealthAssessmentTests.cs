using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class OccupationalHealthAssessmentTests
{
    private static readonly DateOnly ScheduledDate = new(2026, 3, 1);

    [Fact]
    public void Create_Valid_StartsScheduled()
    {
        var assessment = CreateValidAssessment();

        Assert.Equal(OccupationalHealthAssessmentStatus.Scheduled, assessment.Status);
    }

    [Fact]
    public void Complete_AsRestricted_WithoutDetails_Throws()
    {
        var assessment = CreateValidAssessment();

        Assert.Throws<ArgumentException>(() => assessment.Complete(
            FitnessForWorkStatus.Restricted, "Dr. Amina", null, null, null, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Complete_AsFit_MovesToCompleted()
    {
        var assessment = CreateValidAssessment();

        assessment.Complete(FitnessForWorkStatus.Fit, "Dr. Amina", null, null, null, ScheduledDate.AddMonths(12), DateTimeOffset.UtcNow);

        Assert.Equal(OccupationalHealthAssessmentStatus.Completed, assessment.Status);
        Assert.Equal(FitnessForWorkStatus.Fit, assessment.FitnessStatus);
        Assert.Equal(ScheduledDate.AddMonths(12), assessment.NextAssessmentDueDate);
    }

    [Fact]
    public void Complete_AsRestricted_WithEndBeforeStart_Throws()
    {
        var assessment = CreateValidAssessment();
        var start = new DateOnly(2026, 3, 5);
        var end = new DateOnly(2026, 3, 1);

        Assert.Throws<ArgumentException>(() => assessment.Complete(
            FitnessForWorkStatus.Restricted, "Dr. Amina", "No heavy lifting", start, end, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Complete_WhenAlreadyCompleted_Throws()
    {
        var assessment = CreateValidAssessment();
        assessment.Complete(FitnessForWorkStatus.Fit, "Dr. Amina", null, null, null, null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => assessment.Complete(
            FitnessForWorkStatus.Fit, "Dr. Amina", null, null, null, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cancel_FromScheduled_MovesToCancelled()
    {
        var assessment = CreateValidAssessment();

        assessment.Cancel("Employee on leave", DateTimeOffset.UtcNow);

        Assert.Equal(OccupationalHealthAssessmentStatus.Cancelled, assessment.Status);
    }

    [Fact]
    public void Cancel_AfterCompleted_Throws()
    {
        var assessment = CreateValidAssessment();
        assessment.Complete(FitnessForWorkStatus.Fit, "Dr. Amina", null, null, null, null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => assessment.Cancel("Too late", DateTimeOffset.UtcNow));
    }

    private static OccupationalHealthAssessment CreateValidAssessment() =>
        OccupationalHealthAssessment.Create(Guid.NewGuid(), OccupationalAssessmentType.PeriodicExamination, ScheduledDate, null);
}
