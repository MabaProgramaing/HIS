using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Why a returned quantity may not go back on the shelf (spec §28; HIS-093). Coded, because "how
/// much did we waste last quarter and why" is a question a pharmacy answers to its own management,
/// and a free-text reason cannot be counted.
/// </summary>
public enum ReturnIneligibilityReason
{
    /// <summary>The lot is past its expiry date.</summary>
    Expired = 1,

    /// <summary>The lot is blocked by a recall.</summary>
    RecallBlocked = 2,

    /// <summary>The product is marked never-returnable in the catalogue.</summary>
    ProductNotReturnable = 3,

    /// <summary>The packaging was opened or damaged, so nobody can vouch for what is inside.</summary>
    PackagingNotIntact = 4,

    /// <summary>A refrigerated medicine was out of storage longer than the policy allows.</summary>
    ColdChainExceeded = 5,

    /// <summary>Compounded or otherwise made for one patient. Never restocked, whatever it looks like.</summary>
    PatientSpecificPreparation = 6,

    /// <summary>Controlled: the quantity comes back into the register, and destruction is its own chain (HIS-090).</summary>
    ControlledSubstance = 7,

    /// <summary>Returned later than the policy's window.</summary>
    OutsideReturnWindow = 8,
}

/// <summary>
/// One facility's return rules (spec §28; HIS-093). One active row per facility; the resolver takes
/// the facility's row, then the enterprise row (null facility), then the built-in.
///
/// The figures are local decisions. How long a vial may be out of the fridge before nobody will put
/// it back is a judgement a hospital's cold-chain policy makes, not one this code should assert.
/// </summary>
public sealed class ReturnEligibilityPolicy : AuditableEntity
{
    /// <summary>Thirty minutes is the common ward-round figure; a hospital sets its own.</summary>
    public const int BuiltInMaxMinutesOutOfStorage = 30;

    /// <summary>Twenty-four hours: past that, nobody can say where it has been.</summary>
    public const int BuiltInReturnWindowHours = 24;

    /// <summary>
    /// Off by default, and that is the deliberate part. "Silence is not confirmation" is the right
    /// rule and the wrong default: this ships into hospitals whose returns screen has never asked
    /// about packaging, and a policy that refused every restock on the morning it deployed would be
    /// switched off by lunchtime and take the other six checks with it. A facility turns it on when
    /// its screen starts asking.
    /// </summary>
    public const bool BuiltInRequirePackagingIntact = false;

    /// <summary>Null = the enterprise default.</summary>
    public Guid? FacilityId { get; private set; }

    /// <summary>How long a refrigerated medicine may have been out of storage and still be restocked.</summary>
    public int MaxMinutesOutOfStorage { get; private set; }

    /// <summary>How long after the dispense a quantity may still come back to the shelf.</summary>
    public int ReturnWindowHours { get; private set; }

    /// <summary>Whether unopened, undamaged packaging is a condition of restocking.</summary>
    public bool RequirePackagingIntact { get; private set; }

    public bool IsActive { get; private set; }

    private ReturnEligibilityPolicy()
    {
    }

    public static ReturnEligibilityPolicy Create(
        Guid? facilityId,
        int maxMinutesOutOfStorage,
        int returnWindowHours,
        bool requirePackagingIntact)
    {
        var policy = new ReturnEligibilityPolicy
        {
            FacilityId = facilityId,
            IsActive = true,
        };

        policy.Update(maxMinutesOutOfStorage, returnWindowHours, requirePackagingIntact);

        return policy;
    }

    public void Update(int maxMinutesOutOfStorage, int returnWindowHours, bool requirePackagingIntact)
    {
        if (maxMinutesOutOfStorage is < 0 or > 1440)
            throw new ArgumentOutOfRangeException(nameof(maxMinutesOutOfStorage), "Minutes out of storage run from 0 to 1440.");

        if (returnWindowHours is < 1 or > 8760)
            throw new ArgumentOutOfRangeException(nameof(returnWindowHours), "A return window runs from an hour to a year.");

        MaxMinutesOutOfStorage = maxMinutesOutOfStorage;
        ReturnWindowHours = returnWindowHours;
        RequirePackagingIntact = requirePackagingIntact;
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>What is known about one line coming back (spec §28; HIS-093).</summary>
/// <param name="MinutesOutOfStorage">From the cold-chain hand-over (HIS-080), where there was one. Null when nothing recorded it.</param>
/// <param name="PackagingIntact">Null when nobody has said; the policy decides whether silence blocks a restock.</param>
public sealed record ReturnEligibilityInputs(
    bool IsExpired,
    bool IsRecallBlocked,
    bool IsProductReturnable,
    bool IsControlled,
    bool IsPatientSpecificPreparation,
    bool RequiresRefrigeration,
    int? MinutesOutOfStorage,
    bool? PackagingIntact,
    double HoursSinceDispense);

/// <param name="Reasons">Every reason it cannot be restocked, not only the first — a pharmacist fixing one wants to see the rest.</param>
public sealed record ReturnDispositionProposal(
    ReturnDisposition Proposed,
    IReadOnlyList<ReturnIneligibilityReason> Reasons)
{
    public bool CanRestock => Proposed is ReturnDisposition.Restock;
}

/// <summary>
/// The return rules (spec §28; HIS-093), as a pure function of what is known and what the facility
/// has decided.
///
/// It proposes; it does not decide. A pharmacist can still record something else with a reason —
/// what the policy buys is that the default is right and the exception is visible, which is the
/// opposite of a system that silently restocks whatever it is handed.
/// </summary>
public static class ReturnEligibility
{
    public static ReturnDispositionProposal Evaluate(ReturnEligibilityInputs inputs, ReturnEligibilityPolicy policy)
    {
        var reasons = new List<ReturnIneligibilityReason>();

        if (inputs.IsExpired)
            reasons.Add(ReturnIneligibilityReason.Expired);

        if (inputs.IsRecallBlocked)
            reasons.Add(ReturnIneligibilityReason.RecallBlocked);

        if (!inputs.IsProductReturnable)
            reasons.Add(ReturnIneligibilityReason.ProductNotReturnable);

        // Made for one patient: a compounded syringe with somebody's name on it is not stock, whatever
        // it looks like on the shelf.
        if (inputs.IsPatientSpecificPreparation)
            reasons.Add(ReturnIneligibilityReason.PatientSpecificPreparation);

        if (policy.RequirePackagingIntact && inputs.PackagingIntact is not true)
            reasons.Add(ReturnIneligibilityReason.PackagingNotIntact);

        // Only refrigerated medicines are judged on time out of storage, and only where something
        // actually recorded it. No record is not the same as "it was fine", so it counts against a
        // restock exactly as an exceeded limit does.
        if (inputs.RequiresRefrigeration)
        {
            if (inputs.MinutesOutOfStorage is not { } minutes || minutes > policy.MaxMinutesOutOfStorage)
                reasons.Add(ReturnIneligibilityReason.ColdChainExceeded);
        }

        if (inputs.HoursSinceDispense > policy.ReturnWindowHours)
            reasons.Add(ReturnIneligibilityReason.OutsideReturnWindow);

        // Controlled is last and is not a blocker on its own: the quantity comes back into the
        // register either way. It is named so the screen can say the destruction chain applies.
        if (inputs.IsControlled)
            reasons.Add(ReturnIneligibilityReason.ControlledSubstance);

        var blocking = reasons.Where(r => r is not ReturnIneligibilityReason.ControlledSubstance).ToList();

        if (blocking.Count == 0)
            return new ReturnDispositionProposal(ReturnDisposition.Restock, reasons);

        // Expired, recalled or patient-specific means the quantity is destroyed rather than merely
        // taken off the shelf: there is nowhere for it to go back to. Everything else is waste, which
        // is the disposition that still records what came back.
        var destroy = blocking.Any(r => r is ReturnIneligibilityReason.Expired
            or ReturnIneligibilityReason.RecallBlocked
            or ReturnIneligibilityReason.PatientSpecificPreparation);

        return new ReturnDispositionProposal(destroy ? ReturnDisposition.Waste : ReturnDisposition.Quarantine, reasons);
    }

    /// <summary>The proposal in words, for the screen and for the reason stored on the line.</summary>
    public static string Describe(ReturnIneligibilityReason reason) => reason switch
    {
        ReturnIneligibilityReason.Expired => "The lot has expired.",
        ReturnIneligibilityReason.RecallBlocked => "The lot is blocked by a recall.",
        ReturnIneligibilityReason.ProductNotReturnable => "This product is never returned to stock.",
        ReturnIneligibilityReason.PackagingNotIntact => "The packaging is not confirmed intact.",
        ReturnIneligibilityReason.ColdChainExceeded => "It was out of refrigerated storage too long, or nobody recorded how long.",
        ReturnIneligibilityReason.PatientSpecificPreparation => "It was prepared for one patient.",
        ReturnIneligibilityReason.ControlledSubstance => "It is a controlled drug: the register and the destruction chain apply.",
        ReturnIneligibilityReason.OutsideReturnWindow => "It came back outside the return window.",
        _ => reason.ToString(),
    };
}
