using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class InsuranceEnrollmentTests
{
    [Fact]
    public void Create_StartsAsPendingApproval()
    {
        var enrollment = InsuranceEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), 50m, 150m);

        Assert.Equal(InsuranceEnrollmentStatus.PendingApproval, enrollment.Status);
    }

    [Fact]
    public void Approve_SetsApprovedStatusAndCardNumber()
    {
        var enrollment = InsuranceEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), 50m, 150m);

        enrollment.Approve("HR Officer", DateTimeOffset.UtcNow, "CARD-123");

        Assert.Equal(InsuranceEnrollmentStatus.Approved, enrollment.Status);
        Assert.Equal("CARD-123", enrollment.CardNumber);
    }

    [Fact]
    public void Approve_Twice_Throws()
    {
        var enrollment = InsuranceEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), 50m, 150m);
        enrollment.Approve("HR Officer", DateTimeOffset.UtcNow, null);

        Assert.Throws<InvalidOperationException>(() => enrollment.Approve("HR Officer", DateTimeOffset.UtcNow, null));
    }

    [Fact]
    public void SetCardNumber_BeforeApproval_Throws()
    {
        var enrollment = InsuranceEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), 50m, 150m);

        Assert.Throws<InvalidOperationException>(() => enrollment.SetCardNumber("CARD-999"));
    }

    [Fact]
    public void SetCardNumber_AfterApproval_Succeeds()
    {
        var enrollment = InsuranceEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), 50m, 150m);
        enrollment.Approve("HR Officer", DateTimeOffset.UtcNow, null);

        enrollment.SetCardNumber("CARD-999");

        Assert.Equal("CARD-999", enrollment.CardNumber);
    }

    [Fact]
    public void Reject_WhilePendingApproval_SetsRejectedStatus()
    {
        var enrollment = InsuranceEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), 50m, 150m);

        enrollment.Reject("not eligible");

        Assert.Equal(InsuranceEnrollmentStatus.Rejected, enrollment.Status);
    }

    [Fact]
    public void Terminate_BeforeApproval_Throws()
    {
        var enrollment = InsuranceEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), 50m, 150m);

        Assert.Throws<InvalidOperationException>(() => enrollment.Terminate(DateOnly.FromDateTime(DateTime.UtcNow), null));
    }

    [Fact]
    public void Terminate_WithEndDateBeforeStartDate_Throws()
    {
        var startDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var enrollment = InsuranceEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), startDate, 50m, 150m);
        enrollment.Approve("HR Officer", DateTimeOffset.UtcNow, null);

        Assert.Throws<ArgumentException>(() => enrollment.Terminate(startDate.AddDays(-1), null));
    }
}
