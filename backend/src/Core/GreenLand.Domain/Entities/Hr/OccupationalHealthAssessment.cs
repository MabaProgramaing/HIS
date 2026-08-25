using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One occupational health assessment (spec §82) -- covers Pre-Employment Medical Assessment, Periodic
/// Medical Examination, Return to Work, and Fitness to Work review under a single entity distinguished by
/// <see cref="AssessmentType"/>, since all four share the same "scheduled assessment produces a fitness
/// outcome" shape. Deliberately does NOT store detailed clinical findings: spec §82 explicitly instructs
/// "strictly separate sensitive occupational health data from regular HR information... HR may only need
/// Fit for Work = Yes/No/Restricted instead of complete clinical details" -- this build has no separate
/// confidential clinical-records store, so <see cref="Notes"/> is deliberately a short administrative note
/// only; any real clinical documentation attaches through the existing <see cref="EmployeeDocument"/> table
/// (DocumentType.MedicalReport) with a Restricted <see cref="ConfidentialityLevel"/>, never a clinical
/// detail column on this row. Needlestick/Blood/Infectious/Radiation exposure and Vaccinations/Immunity are
/// deliberately NOT folded in here -- they get their own dedicated entities (<see cref="ExposureIncident"/>,
/// <see cref="VaccinationRecord"/>) per spec §83-84's own, meaningfully different field lists.
/// </summary>
public sealed class OccupationalHealthAssessment : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public OccupationalAssessmentType AssessmentType { get; private set; }

    public DateOnly ScheduledDate { get; private set; }

    public string? Notes { get; private set; }

    public OccupationalHealthAssessmentStatus Status { get; private set; }

    public string? ConductedBy { get; private set; }

    public FitnessForWorkStatus? FitnessStatus { get; private set; }

    public string? RestrictionDetails { get; private set; }

    public DateOnly? RestrictionStartDate { get; private set; }

    public DateOnly? RestrictionEndDate { get; private set; }

    public DateOnly? NextAssessmentDueDate { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? CancellationReason { get; private set; }

    private OccupationalHealthAssessment()
    {
    }

    public static OccupationalHealthAssessment Create(
        Guid employeeId, OccupationalAssessmentType assessmentType, DateOnly scheduledDate, string? notes)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new OccupationalHealthAssessment
        {
            EmployeeId = employeeId,
            AssessmentType = assessmentType,
            ScheduledDate = scheduledDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = OccupationalHealthAssessmentStatus.Scheduled
        };
    }

    public void Complete(
        FitnessForWorkStatus fitnessStatus, string conductedBy, string? restrictionDetails,
        DateOnly? restrictionStartDate, DateOnly? restrictionEndDate, DateOnly? nextAssessmentDueDate,
        DateTimeOffset completedAt)
    {
        if (Status != OccupationalHealthAssessmentStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled assessment can be completed.");

        if (string.IsNullOrWhiteSpace(conductedBy))
            throw new ArgumentException("Conducted-by is required.", nameof(conductedBy));

        if (fitnessStatus == FitnessForWorkStatus.Restricted && string.IsNullOrWhiteSpace(restrictionDetails))
            throw new ArgumentException("Restriction details are required when the outcome is Restricted.", nameof(restrictionDetails));

        if (restrictionEndDate is not null && restrictionStartDate is not null && restrictionEndDate < restrictionStartDate)
            throw new ArgumentException("Restriction end date cannot be before the start date.", nameof(restrictionEndDate));

        ConductedBy = conductedBy.Trim();
        FitnessStatus = fitnessStatus;
        RestrictionDetails = fitnessStatus == FitnessForWorkStatus.Restricted
            ? restrictionDetails!.Trim()
            : null;
        RestrictionStartDate = fitnessStatus == FitnessForWorkStatus.Restricted ? restrictionStartDate : null;
        RestrictionEndDate = fitnessStatus == FitnessForWorkStatus.Restricted ? restrictionEndDate : null;
        NextAssessmentDueDate = nextAssessmentDueDate;
        CompletedAt = completedAt;
        Status = OccupationalHealthAssessmentStatus.Completed;
    }

    public void Cancel(string reason, DateTimeOffset cancelledAt)
    {
        if (Status != OccupationalHealthAssessmentStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled assessment can be cancelled.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Cancellation reason is required.", nameof(reason));

        CancellationReason = reason.Trim();
        CancelledAt = cancelledAt;
        Status = OccupationalHealthAssessmentStatus.Cancelled;
    }
}
