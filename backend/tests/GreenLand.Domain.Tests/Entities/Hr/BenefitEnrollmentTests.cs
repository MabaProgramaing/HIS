using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class BenefitEnrollmentTests
{
    [Fact]
    public void Create_Succeeds_AsActive()
    {
        var enrollment = BenefitEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), null, DateOnly.FromDateTime(DateTime.UtcNow), null, null);

        Assert.Equal(BenefitEnrollmentStatus.Active, enrollment.Status);
    }

    [Fact]
    public void Terminate_BeforeEffectiveFrom_Throws()
    {
        var effectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow);
        var enrollment = BenefitEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), null, effectiveFrom, null, null);

        Assert.Throws<ArgumentException>(() => enrollment.Terminate(effectiveFrom.AddDays(-1), null));
    }

    [Fact]
    public void Terminate_WhileActive_SetsTerminatedStatus()
    {
        var effectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow);
        var enrollment = BenefitEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), null, effectiveFrom, null, null);

        enrollment.Terminate(effectiveFrom.AddMonths(6), "employee opted out");

        Assert.Equal(BenefitEnrollmentStatus.Terminated, enrollment.Status);
        Assert.Equal(effectiveFrom.AddMonths(6), enrollment.EffectiveTo);
    }

    [Fact]
    public void Terminate_Twice_Throws()
    {
        var effectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow);
        var enrollment = BenefitEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), null, effectiveFrom, null, null);
        enrollment.Terminate(effectiveFrom.AddMonths(1), null);

        Assert.Throws<InvalidOperationException>(() => enrollment.Terminate(effectiveFrom.AddMonths(2), null));
    }

    [Fact]
    public void Cancel_WhileActive_SetsCancelledStatus()
    {
        var enrollment = BenefitEnrollment.Create(Guid.NewGuid(), Guid.NewGuid(), null, DateOnly.FromDateTime(DateTime.UtcNow), null, null);

        enrollment.Cancel("entered in error");

        Assert.Equal(BenefitEnrollmentStatus.Cancelled, enrollment.Status);
    }
}
