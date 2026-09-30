using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The kinds of medicine a facility governs separately (spec §21, §22). Deliberately four, not one
/// "risky" flag: a hospital can reasonably want a second signature on chemotherapy and a barcode on
/// look-alikes, and collapsing them would make it choose one answer for both.
/// </summary>
public enum HighAlertMedicationClass
{
    HighAlert = 1,
    Controlled = 2,
    Hazardous = 3,

    /// <summary>A medicine in an approved look-alike/sound-alike group (HIS-086).</summary>
    LookAlikeSoundAlike = 4,
}

/// <summary>
/// What has to happen before a medicine of that class leaves the counter (spec §21).
/// </summary>
public enum HighAlertControl
{
    /// <summary>Nothing beyond the ordinary dispense. A facility may decide a class needs no extra step.</summary>
    None = 0,

    /// <summary>A second pharmacist checks and is recorded. The entity already refuses a self-check.</summary>
    IndependentDoubleCheck = 1,

    /// <summary>The product barcode is scanned and matched against the line (HIS-053, HIS-081).</summary>
    BarcodeConfirmation = 2,

    /// <summary>An approved authorization request (HIS-085) stands for the order.</summary>
    WorkflowApproval = 3,

    /// <summary>
    /// The dispenser confirms in words which of the confusable medicines they mean. Only useful for
    /// <see cref="HighAlertMedicationClass.LookAlikeSoundAlike"/>, where the risk is picking the
    /// neighbour on the shelf rather than mis-dosing the right one.
    /// </summary>
    ExplicitConfirmation = 4,
}

/// <summary>
/// One facility's rule for one class (spec §21; HIS-086). One row per (facility, class); the
/// resolver takes the facility's row, then the enterprise row (null facility), then
/// <see cref="BuiltInControl"/>.
///
/// <see cref="AllowOverride"/> is the honest part. A control that can never be overridden stops the
/// one case it was not written for — a crash call at 3 a.m. with one pharmacist in the building —
/// and what happens then is that somebody works around the system and nothing is recorded. An
/// override that demands a coded reason and lands in a report is a better guarantee than a block
/// people learn to route around.
/// </summary>
public sealed class HighAlertPolicy : AuditableEntity
{
    /// <summary>
    /// What applies when nobody has configured anything. This reproduces the rule that was hard-coded
    /// before HIS-086: a second pharmacist for high-alert, controlled and hazardous medicines, and
    /// nothing extra for look-alikes until a facility approves a group and asks for it.
    /// </summary>
    public static HighAlertControl BuiltInControl(HighAlertMedicationClass medicationClass) => medicationClass switch
    {
        HighAlertMedicationClass.HighAlert => HighAlertControl.IndependentDoubleCheck,
        HighAlertMedicationClass.Controlled => HighAlertControl.IndependentDoubleCheck,
        HighAlertMedicationClass.Hazardous => HighAlertControl.IndependentDoubleCheck,
        HighAlertMedicationClass.LookAlikeSoundAlike => HighAlertControl.None,
        _ => HighAlertControl.None,
    };

    /// <summary>Whether an override is allowed when nobody has configured the class.</summary>
    public const bool BuiltInAllowOverride = false;

    /// <summary>Null = the enterprise default.</summary>
    public Guid? FacilityId { get; private set; }

    public HighAlertMedicationClass MedicationClass { get; private set; }

    public HighAlertControl Control { get; private set; }

    /// <summary>Whether a pharmacist may proceed without the control, with a coded reason on the record.</summary>
    public bool AllowOverride { get; private set; }

    public bool IsActive { get; private set; }

    private HighAlertPolicy()
    {
    }

    public static HighAlertPolicy Create(
        Guid? facilityId, HighAlertMedicationClass medicationClass, HighAlertControl control, bool allowOverride)
    {
        var policy = new HighAlertPolicy
        {
            FacilityId = facilityId,
            MedicationClass = medicationClass,
            IsActive = true,
        };

        policy.Update(control, allowOverride);

        return policy;
    }

    public void Update(HighAlertControl control, bool allowOverride)
    {
        // An explicit confirmation is the look-alike control; asking for it on a controlled drug
        // would put a tick box where a second signature belongs.
        if (control is HighAlertControl.ExplicitConfirmation && MedicationClass is not HighAlertMedicationClass.LookAlikeSoundAlike)
            throw new ArgumentException("An explicit confirmation is the look-alike control.", nameof(control));

        Control = control;
        AllowOverride = allowOverride;
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>
/// A control that was required and not performed, with the reason (spec §21 "reportable override
/// history"; HIS-086). Its own row rather than a flag on the dispense, because the question this
/// answers is "how often, where, by whom, and for what reason" — a report, not a footnote.
/// </summary>
public sealed class HighAlertOverride : AuditableEntity
{
    public Guid DispenseId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    public HighAlertMedicationClass MedicationClass { get; private set; }

    /// <summary>The control that was skipped.</summary>
    public HighAlertControl Control { get; private set; }

    public Guid ReasonItemId { get; private set; }

    public string? Comment { get; private set; }

    public Guid OverriddenByUserId { get; private set; }

    public DateTimeOffset OverriddenAt { get; private set; }

    private HighAlertOverride()
    {
    }

    public static HighAlertOverride Create(
        Guid dispenseId,
        Guid medicationConceptId,
        Guid pharmacyLocationId,
        HighAlertMedicationClass medicationClass,
        HighAlertControl control,
        Guid reasonItemId,
        Guid overriddenByUserId,
        DateTimeOffset overriddenAt,
        string? comment = null)
    {
        if (dispenseId == Guid.Empty)
            throw new ArgumentException("A dispense is required.", nameof(dispenseId));

        if (reasonItemId == Guid.Empty)
            throw new ArgumentException("An override is recorded with its coded reason.", nameof(reasonItemId));

        if (overriddenByUserId == Guid.Empty)
            throw new ArgumentException("The person taking the override is required.", nameof(overriddenByUserId));

        return new HighAlertOverride
        {
            DispenseId = dispenseId,
            MedicationConceptId = medicationConceptId,
            PharmacyLocationId = pharmacyLocationId,
            MedicationClass = medicationClass,
            Control = control,
            ReasonItemId = reasonItemId,
            OverriddenByUserId = overriddenByUserId,
            OverriddenAt = overriddenAt,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
        };
    }
}

/// <summary>
/// Which controls a dispense line has to satisfy, given what the medicine is and what the facility
/// asked for. Static and pure so the counter screen and the server reach the same answer, and so
/// every branch can be read in a test without a database.
/// </summary>
public static class HighAlertRules
{
    /// <summary>The classes a medicine belongs to. A medicine can be more than one, and each is governed on its own.</summary>
    public static IReadOnlyList<HighAlertMedicationClass> ClassesOf(
        bool isHighAlert, bool isControlled, bool isHazardous, bool isLookAlike)
    {
        var classes = new List<HighAlertMedicationClass>(4);

        if (isHighAlert)
            classes.Add(HighAlertMedicationClass.HighAlert);

        if (isControlled)
            classes.Add(HighAlertMedicationClass.Controlled);

        if (isHazardous)
            classes.Add(HighAlertMedicationClass.Hazardous);

        if (isLookAlike)
            classes.Add(HighAlertMedicationClass.LookAlikeSoundAlike);

        return classes;
    }

    /// <summary>Whether the control the facility asked for has actually been performed.</summary>
    public static bool IsSatisfied(
        HighAlertControl control,
        bool hasIndependentCheck,
        bool hasBarcodeConfirmation,
        bool hasWorkflowApproval,
        bool hasExplicitConfirmation) => control switch
    {
        HighAlertControl.None => true,
        HighAlertControl.IndependentDoubleCheck => hasIndependentCheck,
        HighAlertControl.BarcodeConfirmation => hasBarcodeConfirmation,
        HighAlertControl.WorkflowApproval => hasWorkflowApproval,
        HighAlertControl.ExplicitConfirmation => hasExplicitConfirmation,
        _ => true,
    };
}
