using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// How risky this order is, which is what decides how old its parameters may be (spec §20, §35;
/// HIS-088).
///
/// The classes are ordered deliberately: an order can be several of these at once -- a high-alert
/// infusion for a child whose drug is renally cleared -- and the strictest that applies is the one
/// that governs. Ranking them in the enum keeps that rule in one place instead of in every caller.
/// </summary>
public enum ParameterRiskClass
{
    /// <summary>Nothing about the order demands a recent weight or laboratory result.</summary>
    Standard = 1,

    /// <summary>The medicine is hepatically cleared; liver function matters and changes slowly.</summary>
    HepaticAdjusted = 2,

    /// <summary>The medicine is renally cleared; the weight and creatinine are load-bearing.</summary>
    RenalAdjusted = 3,

    /// <summary>The patient is a child: the dose is computed from a weight, so the weight must be today's.</summary>
    Paediatric = 4,

    /// <summary>A high-alert, hazardous or chemotherapy medicine, where a wrong dose is not recoverable.</summary>
    HighAlert = 5,
}

/// <summary>
/// One facility's freshness rule for one risk class (spec §20, §35; HIS-088). One row per
/// (facility, risk class); the resolver takes the facility's row, then the enterprise row (null
/// facility), then the built-in — which is the figure from configuration, so a facility that
/// configures nothing behaves exactly as it did before this existed.
///
/// <see cref="AllowStaleOverride"/> is the point of the whole entity. Until now a missing or stale
/// parameter was a block with an override behind a permission, for every order alike. That is the
/// right answer for an ordinary adult order and the wrong one for chemotherapy dosed by body surface
/// area: there, a weight from last month is not a warning to accept, it is a number that must be
/// obtained before anyone signs. High-risk classes default to refusing.
/// </summary>
public sealed class PatientParameterFreshnessPolicy : AuditableEntity
{
    /// <summary>Null = the enterprise default.</summary>
    public Guid? FacilityId { get; private set; }

    public ParameterRiskClass RiskClass { get; private set; }

    public int WeightMaxAgeDays { get; private set; }

    public int CreatinineMaxAgeDays { get; private set; }

    public int HepaticMaxAgeDays { get; private set; }

    /// <summary>
    /// Whether a pharmacist may sign anyway, with the stale-parameter permission and a reason.
    /// False means refuse: get the number.
    /// </summary>
    public bool AllowStaleOverride { get; private set; }

    /// <summary>Which equation this facility estimates renal function with for this class.</summary>
    public RenalFunctionMethod RenalMethod { get; private set; }

    public bool IsActive { get; private set; }

    private PatientParameterFreshnessPolicy()
    {
    }

    /// <summary>Whether a class refuses a stale parameter when nobody has configured anything.</summary>
    public static bool BuiltInAllowStaleOverride(ParameterRiskClass riskClass) =>
        riskClass is not (ParameterRiskClass.HighAlert or ParameterRiskClass.Paediatric);

    public const RenalFunctionMethod BuiltInRenalMethod = RenalFunctionMethod.CockcroftGault;

    public static PatientParameterFreshnessPolicy Create(
        Guid? facilityId,
        ParameterRiskClass riskClass,
        int weightMaxAgeDays,
        int creatinineMaxAgeDays,
        int hepaticMaxAgeDays,
        bool allowStaleOverride,
        RenalFunctionMethod renalMethod = BuiltInRenalMethod)
    {
        var policy = new PatientParameterFreshnessPolicy
        {
            FacilityId = facilityId,
            RiskClass = riskClass,
            IsActive = true,
        };

        policy.Update(weightMaxAgeDays, creatinineMaxAgeDays, hepaticMaxAgeDays, allowStaleOverride, renalMethod);

        return policy;
    }

    public void Update(
        int weightMaxAgeDays,
        int creatinineMaxAgeDays,
        int hepaticMaxAgeDays,
        bool allowStaleOverride,
        RenalFunctionMethod renalMethod)
    {
        // A zero-day limit would mean "measured this instant", which nothing can satisfy; an
        // unbounded one would mean the policy is not a policy. A year is generous and still finite.
        WeightMaxAgeDays = Bounded(weightMaxAgeDays, nameof(weightMaxAgeDays));
        CreatinineMaxAgeDays = Bounded(creatinineMaxAgeDays, nameof(creatinineMaxAgeDays));
        HepaticMaxAgeDays = Bounded(hepaticMaxAgeDays, nameof(hepaticMaxAgeDays));
        AllowStaleOverride = allowStaleOverride;
        RenalMethod = renalMethod;
    }

    public void Deactivate() => IsActive = false;

    private static int Bounded(int days, string name) => days is < 1 or > 365
        ? throw new ArgumentOutOfRangeException(name, days, "A parameter's maximum age must be between 1 and 365 days.")
        : days;
}
