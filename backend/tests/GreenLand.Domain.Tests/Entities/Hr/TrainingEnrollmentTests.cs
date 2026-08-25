using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class TrainingEnrollmentTests
{
    [Fact]
    public void Create_Valid_StartsEnrolled()
    {
        var enrollment = CreateValidEnrollment();

        Assert.Equal(TrainingEnrollmentStatus.Enrolled, enrollment.Status);
    }

    [Fact]
    public void MarkCompleted_WhenNotEnrolled_Throws()
    {
        var enrollment = CreateValidEnrollment();
        enrollment.MarkNoShow();

        Assert.Throws<InvalidOperationException>(() => enrollment.MarkCompleted(DateOnly.FromDateTime(DateTime.UtcNow), 90, null));
    }

    [Fact]
    public void MarkCompleted_WithOutOfRangeScore_Throws()
    {
        var enrollment = CreateValidEnrollment();

        Assert.Throws<ArgumentException>(() => enrollment.MarkCompleted(DateOnly.FromDateTime(DateTime.UtcNow), 150, null));
    }

    [Fact]
    public void MarkCompleted_Valid_SetsCompletionFields()
    {
        var enrollment = CreateValidEnrollment();
        var completionDate = DateOnly.FromDateTime(DateTime.UtcNow);

        enrollment.MarkCompleted(completionDate, 92, "CERT-001");

        Assert.Equal(TrainingEnrollmentStatus.Completed, enrollment.Status);
        Assert.Equal(completionDate, enrollment.CompletionDate);
        Assert.Equal("CERT-001", enrollment.CertificateReference);
    }

    [Fact]
    public void MarkFailed_Valid_Succeeds()
    {
        var enrollment = CreateValidEnrollment();

        enrollment.MarkFailed(DateOnly.FromDateTime(DateTime.UtcNow), 40, "Did not pass the exam");

        Assert.Equal(TrainingEnrollmentStatus.Failed, enrollment.Status);
    }

    [Fact]
    public void MarkNoShow_WhenNotEnrolled_Throws()
    {
        var enrollment = CreateValidEnrollment();
        enrollment.Cancel();

        Assert.Throws<InvalidOperationException>(() => enrollment.MarkNoShow());
    }

    [Fact]
    public void Cancel_FromEnrolled_Succeeds()
    {
        var enrollment = CreateValidEnrollment();

        enrollment.Cancel();

        Assert.Equal(TrainingEnrollmentStatus.Cancelled, enrollment.Status);
    }

    private static TrainingEnrollment CreateValidEnrollment() =>
        TrainingEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
}
