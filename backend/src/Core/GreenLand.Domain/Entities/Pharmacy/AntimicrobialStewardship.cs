using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Why a course was stopped, as the stewardship team counts it (spec §23; HIS-089). A coded reason
/// rather than a note, because "how many courses ended because the culture came back negative" is a
/// question the programme has to answer, and free text cannot answer it.
/// </summary>
public enum AntimicrobialStopReason
{
    /// <summary>The planned course finished.</summary>
    CourseCompleted = 1,

    /// <summary>Narrowed to a targeted agent once the culture reported.</summary>
    DeEscalated = 2,

    /// <summary>Broadened because the patient was not responding or the organism was resistant.</summary>
    Escalated = 3,

    /// <summary>The same agent, switched from intravenous to oral.</summary>
    SwitchedToOral = 4,

    /// <summary>The infection was ruled out.</summary>
    InfectionExcluded = 5,

    /// <summary>An adverse reaction.</summary>
    AdverseReaction = 6,

    /// <summary>The patient left, died, or the order was otherwise overtaken.</summary>
    NoLongerApplicable = 7,
}

/// <summary>
/// One antimicrobial course (spec §23; HIS-089): the clinical context an antimicrobial order needs
/// and the dates a stewardship programme actually works from.
///
/// Held beside the pharmacy order rather than on it. An order is a request to supply a medicine; a
/// course is a treatment decision with a beginning, a review and an end, and the two have different
/// lifetimes — an amended order (HIS-082) starts a new version of the request without restarting the
/// therapy, and the days of therapy have to keep counting across that.
/// </summary>
public sealed class AntimicrobialCourse : AuditableEntity
{
    public Guid PharmacyOrderId { get; private set; }

    public Guid PatientId { get; private set; }

    /// <summary>The indication, from the controlled list. Never free text: §23 counts indications.</summary>
    public Guid? IndicationItemId { get; private set; }

    /// <summary>
    /// The culture this course is being treated against, as an EMR laboratory result. Null while
    /// the therapy is empirical, which is most of the first 48 hours and is the point: a course with
    /// a result and no de-escalation is exactly what the worklist is looking for.
    /// </summary>
    public Guid? CultureLaboratoryResultId { get; private set; }

    public int? PlannedDurationDays { get; private set; }

    public DateOnly StartDate { get; private set; }

    /// <summary>When somebody should look at this again. The policy's review interval sets it; a pharmacist may move it.</summary>
    public DateOnly? ReviewDueDate { get; private set; }

    public DateOnly? StopDate { get; private set; }

    public AntimicrobialStopReason? StopReason { get; private set; }

    /// <summary>Narrowed after a culture reported.</summary>
    public bool IsDeEscalated { get; private set; }

    public DateTimeOffset? DeEscalatedAt { get; private set; }

    /// <summary>Switched from intravenous to the oral equivalent.</summary>
    public bool IsSwitchedToOral { get; private set; }

    public DateTimeOffset? SwitchedToOralAt { get; private set; }

    public string? Notes { get; private set; }

    public bool IsActive => StopDate is null;

    private AntimicrobialCourse()
    {
    }

    public static AntimicrobialCourse Create(Guid pharmacyOrderId, Guid patientId, DateOnly startDate)
    {
        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        return new AntimicrobialCourse
        {
            PharmacyOrderId = pharmacyOrderId,
            PatientId = patientId,
            StartDate = startDate,
        };
    }

    public void SetContext(Guid? indicationItemId, Guid? cultureLaboratoryResultId, int? plannedDurationDays, string? notes)
    {
        if (plannedDurationDays is < 1 or > 365)
            throw new ArgumentOutOfRangeException(nameof(plannedDurationDays), "A planned duration must be between 1 and 365 days.");

        IndicationItemId = indicationItemId;
        CultureLaboratoryResultId = cultureLaboratoryResultId;
        PlannedDurationDays = plannedDurationDays;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void ScheduleReview(DateOnly reviewDueDate)
    {
        if (reviewDueDate < StartDate)
            throw new ArgumentException("A review cannot fall before the course started.", nameof(reviewDueDate));

        ReviewDueDate = reviewDueDate;
    }

    public void Stop(DateOnly stopDate, AntimicrobialStopReason reason)
    {
        if (StopDate is not null)
            throw new InvalidOperationException("This course has already been stopped.");

        if (stopDate < StartDate)
            throw new ArgumentException("A course cannot stop before it started.", nameof(stopDate));

        StopDate = stopDate;
        StopReason = reason;
    }

    /// <summary>
    /// Records that the course was narrowed. Deliberately separate from stopping: a de-escalation is
    /// a new, narrower course, and marking the old one tells the programme the opportunity was taken
    /// rather than missed.
    /// </summary>
    public void MarkDeEscalated(DateTimeOffset at)
    {
        IsDeEscalated = true;
        DeEscalatedAt = at;
    }

    public void MarkSwitchedToOral(DateTimeOffset at)
    {
        IsSwitchedToOral = true;
        SwitchedToOralAt = at;
    }
}

/// <summary>
/// One facility's stewardship rules (spec §23; HIS-089). One active row per facility; the resolver
/// takes the facility's row, then the enterprise row (null facility), then the built-in.
///
/// <see cref="AuthorizationThreshold"/> is the interesting one. §6 already gates a non-formulary or
/// restricted medicine on an approved request; this says which *antimicrobial* levels need the same
/// before a pharmacist signs, which is a stewardship decision and not a formulary one — a hospital
/// with a carbapenem problem sets it lower than one without.
/// </summary>
public sealed class AntimicrobialPolicy : AuditableEntity
{
    /// <summary>At or above this level, an approved authorization is needed before verification.</summary>
    public const AntimicrobialRestrictionLevel BuiltInAuthorizationThreshold = AntimicrobialRestrictionLevel.ApprovalRequired;

    /// <summary>Three days is the usual first review point: long enough for a culture, short enough to matter.</summary>
    public const int BuiltInReviewIntervalDays = 3;

    /// <summary>Past this, a course is on the worklist as a duration exception unless somebody set a longer plan.</summary>
    public const int BuiltInMaxDurationDays = 14;

    /// <summary>Null = the enterprise default.</summary>
    public Guid? FacilityId { get; private set; }

    public AntimicrobialRestrictionLevel AuthorizationThreshold { get; private set; }

    public int ReviewIntervalDays { get; private set; }

    public int MaxDurationDays { get; private set; }

    /// <summary>Whether a coded indication is required before an antimicrobial order can be verified.</summary>
    public bool RequireIndication { get; private set; }

    public bool IsActive { get; private set; }

    private AntimicrobialPolicy()
    {
    }

    public static AntimicrobialPolicy Create(
        Guid? facilityId,
        AntimicrobialRestrictionLevel authorizationThreshold,
        int reviewIntervalDays,
        int maxDurationDays,
        bool requireIndication)
    {
        var policy = new AntimicrobialPolicy
        {
            FacilityId = facilityId,
            IsActive = true,
        };

        policy.Update(authorizationThreshold, reviewIntervalDays, maxDurationDays, requireIndication);

        return policy;
    }

    public void Update(
        AntimicrobialRestrictionLevel authorizationThreshold,
        int reviewIntervalDays,
        int maxDurationDays,
        bool requireIndication)
    {
        // A threshold of NotAntimicrobial would gate every medicine in the hospital on a stewardship
        // approval, which is not a stricter policy but a broken one.
        if (authorizationThreshold is AntimicrobialRestrictionLevel.NotAntimicrobial)
            throw new ArgumentException("A threshold must name an antimicrobial level.", nameof(authorizationThreshold));

        if (reviewIntervalDays is < 1 or > 30)
            throw new ArgumentOutOfRangeException(nameof(reviewIntervalDays), "A review interval must be between 1 and 30 days.");

        if (maxDurationDays is < 1 or > 365)
            throw new ArgumentOutOfRangeException(nameof(maxDurationDays), "A maximum duration must be between 1 and 365 days.");

        AuthorizationThreshold = authorizationThreshold;
        ReviewIntervalDays = reviewIntervalDays;
        MaxDurationDays = maxDurationDays;
        RequireIndication = requireIndication;
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>
/// The stewardship arithmetic (spec §23; HIS-089), as pure functions, because the numbers a
/// programme reports are audited and "the dashboard said so" is not a defence.
/// </summary>
public static class StewardshipMath
{
    /// <summary>
    /// Days of therapy for one course inside a window: one day for each calendar day on which the
    /// patient was on the agent, counting the start day and the stop day. DOT deliberately does not
    /// care how many doses fell on a day — one dose of one agent is one day of therapy for that
    /// agent, which is what makes DOT comparable between hospitals.
    /// </summary>
    public static int DaysOfTherapy(DateOnly start, DateOnly? stop, DateOnly windowStart, DateOnly windowEnd)
    {
        if (windowEnd < windowStart)
            return 0;

        var from = start > windowStart ? start : windowStart;
        var to = stop is { } stopped && stopped < windowEnd ? stopped : windowEnd;

        return to < from ? 0 : to.DayNumber - from.DayNumber + 1;
    }

    /// <summary>Days of therapy per 1000 patient-days, the figure §23 asks for. Zero patient-days is no rate at all, not zero.</summary>
    public static decimal PerThousandPatientDays(int daysOfTherapy, int patientDays) =>
        patientDays <= 0 ? 0m : Math.Round(daysOfTherapy * 1000m / patientDays, 1);

    /// <summary>
    /// Whether a course is a candidate to move off the drip (spec §23). The medicine must have an
    /// oral equivalent in the catalogue, the order must actually be intravenous, the patient must
    /// have been on it long enough for the switch to be a real question, and it must not already
    /// have been switched.
    /// </summary>
    public static bool IsIntravenousToOralCandidate(
        bool isIntravenous,
        bool hasOralEquivalent,
        bool alreadySwitched,
        int daysOfTherapy,
        int minimumDays = 2) =>
        isIntravenous && hasOralEquivalent && !alreadySwitched && daysOfTherapy >= minimumDays;

    /// <summary>
    /// Whether the culture has reported and nobody has narrowed the therapy yet. Not a judgement
    /// that narrowing is right — the pharmacist makes that — only that the question is now askable.
    /// </summary>
    public static bool IsDeEscalationOpportunity(bool hasCultureResult, bool alreadyDeEscalated) =>
        hasCultureResult && !alreadyDeEscalated;

    /// <summary>The day the next review falls due: the course's own plan, or the policy's interval from the start.</summary>
    public static DateOnly ReviewDue(DateOnly start, DateOnly? explicitReview, int reviewIntervalDays) =>
        explicitReview ?? start.AddDays(reviewIntervalDays);

    /// <summary>
    /// Whether the course has run past what was planned for it. The prescriber's own planned duration
    /// wins where there is one — a six-week course of endocarditis treatment is not an exception
    /// because the default ceiling is fourteen days.
    /// </summary>
    public static bool IsDurationExceeded(int daysOfTherapy, int? plannedDurationDays, int policyMaxDays) =>
        daysOfTherapy > (plannedDurationDays ?? policyMaxDays);
}
