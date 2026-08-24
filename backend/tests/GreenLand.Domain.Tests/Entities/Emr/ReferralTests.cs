using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ReferralTests
{
    private static Referral CreateReferral() =>
        Referral.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Cardiology", "Evaluate for arrhythmia",
            OrderPriority.Routine, ReferralType.External, ReferralDirection.Outgoing, DateTimeOffset.UtcNow);

    [Fact]
    public void Create_SetsStatusPending_AndRaisesDomainEvent()
    {
        var referral = CreateReferral();

        Assert.Equal(ReferralStatus.Pending, referral.Status);
        Assert.Single(referral.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptySpecialty_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Referral.Create(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "", "Reason",
                OrderPriority.Routine, ReferralType.External, ReferralDirection.Outgoing, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void FullForwardLifecycle_Succeeds()
    {
        var referral = CreateReferral();

        referral.Accept(Guid.NewGuid());
        Assert.Equal(ReferralStatus.Accepted, referral.Status);

        referral.Complete("Patient seen, started on beta-blocker");
        Assert.Equal(ReferralStatus.Completed, referral.Status);
        Assert.Equal("Patient seen, started on beta-blocker", referral.Outcome);
    }

    [Fact]
    public void Complete_CanSkipAccepted_DirectlyFromPending()
    {
        var referral = CreateReferral();

        referral.Complete("Handled same day");

        Assert.Equal(ReferralStatus.Completed, referral.Status);
    }

    [Fact]
    public void Decline_SetsOutcomeToReason()
    {
        var referral = CreateReferral();

        referral.Decline("Specialty not accepting new referrals");

        Assert.Equal(ReferralStatus.Declined, referral.Status);
        Assert.Equal("Specialty not accepting new referrals", referral.Outcome);
    }

    [Fact]
    public void Complete_AfterAlreadyCompleted_ThrowsInvalidOperation()
    {
        var referral = CreateReferral();
        referral.Complete("Done");

        Assert.Throws<InvalidOperationException>(() => referral.Complete("Again"));
    }

    [Fact]
    public void Complete_WithEmptyOutcome_Throws()
    {
        var referral = CreateReferral();

        Assert.Throws<ArgumentException>(() => referral.Complete(" "));
    }
}
