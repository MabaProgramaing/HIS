using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The return rules on their own (spec §28; HIS-093). Before this, a restock was refused for two
/// reasons — expired and recalled — and accepted on the word of whoever typed it for everything
/// else. These are the other five.
/// </summary>
public class ReturnEligibilityTests
{
    private static ReturnEligibilityPolicy Policy(
        int maxMinutesOutOfStorage = 30,
        int returnWindowHours = 24,
        bool requirePackagingIntact = true) =>
        ReturnEligibilityPolicy.Create(null, maxMinutesOutOfStorage, returnWindowHours, requirePackagingIntact);

    private static ReturnEligibilityInputs Inputs(
        bool isExpired = false,
        bool isRecallBlocked = false,
        bool isProductReturnable = true,
        bool isControlled = false,
        bool isPatientSpecific = false,
        bool requiresRefrigeration = false,
        int? minutesOutOfStorage = null,
        bool? packagingIntact = true,
        double hoursSinceDispense = 1) =>
        new(isExpired, isRecallBlocked, isProductReturnable, isControlled, isPatientSpecific,
            requiresRefrigeration, minutesOutOfStorage, packagingIntact, hoursSinceDispense);

    [Fact]
    public void AnOrdinaryUnopenedReturn_GoesBackOnTheShelf()
    {
        var proposal = ReturnEligibility.Evaluate(Inputs(), Policy());

        Assert.Equal(ReturnDisposition.Restock, proposal.Proposed);
        Assert.True(proposal.CanRestock);
        Assert.Empty(proposal.Reasons);
    }

    [Fact]
    public void ACompoundedPreparation_IsNeverRestocked()
    {
        // Everything else about it is perfect. It still does not go back: a syringe with somebody's
        // name on it is not stock, whatever it looks like on the shelf.
        var proposal = ReturnEligibility.Evaluate(Inputs(isPatientSpecific: true), Policy());

        Assert.False(proposal.CanRestock);
        Assert.Contains(ReturnIneligibilityReason.PatientSpecificPreparation, proposal.Reasons);

        // And it is destroyed rather than quarantined: there is nowhere for it to go back to.
        Assert.Equal(ReturnDisposition.Waste, proposal.Proposed);
    }

    [Fact]
    public void ARefrigeratedMedicine_IsJudgedOnItsTimeOutOfStorage()
    {
        var policy = Policy(maxMinutesOutOfStorage: 30);

        var withinLimit = ReturnEligibility.Evaluate(
            Inputs(requiresRefrigeration: true, minutesOutOfStorage: 20), policy);

        Assert.True(withinLimit.CanRestock);

        var overLimit = ReturnEligibility.Evaluate(
            Inputs(requiresRefrigeration: true, minutesOutOfStorage: 45), policy);

        Assert.False(overLimit.CanRestock);
        Assert.Contains(ReturnIneligibilityReason.ColdChainExceeded, overLimit.Reasons);

        // Quarantine, not destruction: the vial exists and somebody may still decide what to do with
        // it. Only expired, recalled and patient-specific go straight to waste.
        Assert.Equal(ReturnDisposition.Quarantine, overLimit.Proposed);
    }

    [Fact]
    public void NoColdChainRecordAtAll_CountsAgainstARestock_NotForIt()
    {
        // "Nobody recorded it" and "it was fine" are different facts, and a system that treats the
        // first as the second is the reason this check is worth having.
        var unrecorded = ReturnEligibility.Evaluate(
            Inputs(requiresRefrigeration: true, minutesOutOfStorage: null), Policy());

        Assert.False(unrecorded.CanRestock);
        Assert.Contains(ReturnIneligibilityReason.ColdChainExceeded, unrecorded.Reasons);

        // A medicine that does not need refrigeration is not judged on it at all.
        var ambient = ReturnEligibility.Evaluate(
            Inputs(requiresRefrigeration: false, minutesOutOfStorage: null), Policy());

        Assert.True(ambient.CanRestock);
    }

    [Fact]
    public void PackagingIsJudgedOnlyWhereTheFacilityAsksForIt()
    {
        var strict = Policy(requirePackagingIntact: true);

        Assert.False(ReturnEligibility.Evaluate(Inputs(packagingIntact: false), strict).CanRestock);

        // Silence is not confirmation.
        Assert.False(ReturnEligibility.Evaluate(Inputs(packagingIntact: null), strict).CanRestock);

        var relaxed = Policy(requirePackagingIntact: false);

        Assert.True(ReturnEligibility.Evaluate(Inputs(packagingIntact: null), relaxed).CanRestock);
        Assert.True(ReturnEligibility.Evaluate(Inputs(packagingIntact: false), relaxed).CanRestock);
    }

    [Fact]
    public void AProductMarkedNeverReturnable_IsNeverReturned()
    {
        var proposal = ReturnEligibility.Evaluate(Inputs(isProductReturnable: false), Policy());

        Assert.False(proposal.CanRestock);
        Assert.Contains(ReturnIneligibilityReason.ProductNotReturnable, proposal.Reasons);
        Assert.Equal(ReturnDisposition.Quarantine, proposal.Proposed);
    }

    [Fact]
    public void TheReturnWindowBinds()
    {
        var policy = Policy(returnWindowHours: 24);

        Assert.True(ReturnEligibility.Evaluate(Inputs(hoursSinceDispense: 23.5), policy).CanRestock);

        var late = ReturnEligibility.Evaluate(Inputs(hoursSinceDispense: 48), policy);

        Assert.False(late.CanRestock);
        Assert.Contains(ReturnIneligibilityReason.OutsideReturnWindow, late.Reasons);
    }

    [Fact]
    public void ControlledIsNamedButDoesNotBlockARestock_TheRegisterHandlesIt()
    {
        var proposal = ReturnEligibility.Evaluate(Inputs(isControlled: true), Policy());

        // The quantity comes back into the register either way (HIS-090); the flag is there so the
        // screen can say the destruction chain applies, not to stop the restock.
        Assert.True(proposal.CanRestock);
        Assert.Contains(ReturnIneligibilityReason.ControlledSubstance, proposal.Reasons);
    }

    [Fact]
    public void EveryReasonIsReported_NotOnlyTheFirst()
    {
        // A pharmacist who fixes the packaging wants to see that the cold chain is still against them.
        var proposal = ReturnEligibility.Evaluate(
            Inputs(
                isExpired: true,
                requiresRefrigeration: true,
                minutesOutOfStorage: 120,
                packagingIntact: false,
                hoursSinceDispense: 72),
            Policy());

        Assert.False(proposal.CanRestock);
        Assert.Contains(ReturnIneligibilityReason.Expired, proposal.Reasons);
        Assert.Contains(ReturnIneligibilityReason.ColdChainExceeded, proposal.Reasons);
        Assert.Contains(ReturnIneligibilityReason.PackagingNotIntact, proposal.Reasons);
        Assert.Contains(ReturnIneligibilityReason.OutsideReturnWindow, proposal.Reasons);

        // Expired wins the disposition: there is nowhere to put it back.
        Assert.Equal(ReturnDisposition.Waste, proposal.Proposed);
    }

    [Fact]
    public void APolicysFiguresHaveToBeFiguresAPersonCouldWorkTo()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ReturnEligibilityPolicy.Create(null, -1, 24, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReturnEligibilityPolicy.Create(null, 30, 0, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReturnEligibilityPolicy.Create(null, 30, 100000, true));
    }

    [Fact]
    public void TheCreditNamesTheChargeItReverses_AndTheReturnThatCausedIt()
    {
        var dispenseId = Guid.NewGuid();
        var dispenseLineId = Guid.NewGuid();
        var patientId = Guid.NewGuid();
        var encounterId = Guid.NewGuid();

        var pharmacyReturn = PharmacyReturn.Create(
            "RET-1", dispenseId, Guid.NewGuid(), patientId, encounterId, Guid.NewGuid(), Guid.NewGuid(),
            DateTimeOffset.UtcNow);

        pharmacyReturn.RaiseLineCredited(
            dispenseLineId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2m, Guid.NewGuid());

        var credit = Assert.Single(pharmacyReturn.DomainEvents.OfType<DispenseLineChargeReversedDomainEvent>());

        // Billing credits by identity rather than by matching, so the charge's own key is on the
        // event rather than implied by the aggregate id (spec §28, §41).
        Assert.Equal(dispenseLineId, credit.OriginalChargeSourceId);
        Assert.Equal(dispenseLineId, credit.DispenseLineId);
        Assert.Equal(dispenseId, credit.DispenseId);
        Assert.Equal(patientId, credit.PatientId);
        Assert.Equal(2m, credit.Quantity);

        // And the return that caused it, which a dispense reversal does not carry.
        Assert.Equal(pharmacyReturn.Id, credit.PharmacyReturnId);
    }

    [Fact]
    public void EveryReasonReadsAsASentence()
    {
        foreach (var reason in Enum.GetValues<ReturnIneligibilityReason>())
        {
            var described = ReturnEligibility.Describe(reason);

            Assert.False(string.IsNullOrWhiteSpace(described));
            Assert.NotEqual(reason.ToString(), described);
        }
    }
}
