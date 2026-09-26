using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

public class ClinicalPharmacyInterventionTests
{
    private static ClinicalPharmacyIntervention Create() =>
        ClinicalPharmacyIntervention.Create(
            Guid.NewGuid(), InterventionType.RenalAdjustment, VerificationIssueSeverity.Significant,
            "Reduce to 250 mg twice daily for CrCl 30.", Guid.NewGuid(), DateTimeOffset.UtcNow);

    [Fact]
    public void Create_StartsPending()
    {
        // An unanswered recommendation is not an accepted one, and the acceptance rate depends on it.
        var intervention = Create();

        Assert.Equal(InterventionOutcome.Pending, intervention.Outcome);
        Assert.False(intervention.CountsTowardAcceptanceRate);
        Assert.False(intervention.WasAccepted);
    }

    [Fact]
    public void Create_WithoutARecommendation_Throws()
    {
        Assert.Throws<ArgumentException>(() => ClinicalPharmacyIntervention.Create(
            Guid.NewGuid(), InterventionType.Other, VerificationIssueSeverity.Informational, "   ",
            Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordOutcome_Rejected_RequiresTheReason()
    {
        // A rejection that says nothing teaches the pharmacy nothing.
        var intervention = Create();

        Assert.Throws<ArgumentException>(() => intervention.RecordOutcome(
            InterventionOutcome.Rejected, null, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordOutcome_AcceptedNeedsNoReason()
    {
        var intervention = Create();

        intervention.RecordOutcome(InterventionOutcome.Accepted, null, Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.True(intervention.WasAccepted);
        Assert.True(intervention.CountsTowardAcceptanceRate);
        Assert.NotNull(intervention.RespondedAt);
    }

    [Fact]
    public void RecordOutcome_Twice_Throws()
    {
        var intervention = Create();
        intervention.RecordOutcome(InterventionOutcome.Accepted, null, Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => intervention.RecordOutcome(
            InterventionOutcome.Rejected, "changed my mind", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordOutcome_PendingIsNotAnOutcome()
    {
        var intervention = Create();

        Assert.Throws<ArgumentException>(() => intervention.RecordOutcome(
            InterventionOutcome.Pending, null, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData(InterventionOutcome.Accepted, true, true)]
    [InlineData(InterventionOutcome.AcceptedWithModification, true, true)]
    [InlineData(InterventionOutcome.Rejected, true, false)]
    [InlineData(InterventionOutcome.NotApplicable, false, false)]
    public void AcceptanceRateMembership(InterventionOutcome outcome, bool counts, bool acceptedFlag)
    {
        var intervention = Create();
        intervention.RecordOutcome(outcome, "reason", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(counts, intervention.CountsTowardAcceptanceRate);
        Assert.Equal(acceptedFlag, intervention.WasAccepted);
    }

    [Fact]
    public void Withdraw_ExcludesItFromTheAcceptanceRate()
    {
        // A withdrawn recommendation never reached a clinical decision, so it belongs in neither side.
        var intervention = Create();

        intervention.Withdraw(DateTimeOffset.UtcNow, Guid.NewGuid());

        Assert.Equal(InterventionOutcome.Withdrawn, intervention.Outcome);
        Assert.False(intervention.CountsTowardAcceptanceRate);
    }

    [Fact]
    public void Withdraw_AfterAnOutcome_Throws()
    {
        var intervention = Create();
        intervention.RecordOutcome(InterventionOutcome.Accepted, null, Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => intervention.Withdraw(DateTimeOffset.UtcNow, Guid.NewGuid()));
    }
}
