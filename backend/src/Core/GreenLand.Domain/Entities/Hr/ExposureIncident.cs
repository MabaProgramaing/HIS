using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// An occupational exposure incident (spec §84): Incident → Assessment → Treatment/Follow-up → Testing →
/// Work Restrictions → Clearance → Closure. The middle stages are tracked as fields/child rows on top of a
/// deliberately compact three-value <see cref="ExposureIncidentStatus"/> (Reported/UnderManagement/Closed)
/// rather than one status value per spec sub-step, since several of them (testing, restrictions) can
/// legitimately happen more than once or in parallel during the same "under management" window. Follow-up
/// lab testing is tracked via append-only child <see cref="ExposureFollowUpTest"/> rows (a needlestick
/// exposure typically needs several rounds of testing over months). <see cref="Close"/> requires the case
/// to have been <see cref="ClearForDuty"/>-d and to have no pending follow-up test, mirroring
/// <see cref="PerformanceImprovementPlan.Close"/>'s "caller pre-checks and passes the answer in" shape.
/// </summary>
public sealed class ExposureIncident : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public ExposureType ExposureType { get; private set; }

    public DateTimeOffset IncidentDateTime { get; private set; }

    public string Description { get; private set; } = null!;

    public string? SourceDetails { get; private set; }

    public string ImmediateActionTaken { get; private set; } = null!;

    public string? ReportedBy { get; private set; }

    public ExposureIncidentStatus Status { get; private set; }

    public DateTimeOffset? AssessedAt { get; private set; }

    public string? AssessmentNotes { get; private set; }

    public bool ProphylaxisGiven { get; private set; }

    public string? ProphylaxisDetails { get; private set; }

    public bool WorkRestrictionApplied { get; private set; }

    public string? WorkRestrictionDetails { get; private set; }

    public DateOnly? WorkRestrictionStartDate { get; private set; }

    public DateOnly? WorkRestrictionEndDate { get; private set; }

    public DateTimeOffset? ClearedAt { get; private set; }

    public string? ClearedBy { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? ClosureNotes { get; private set; }

    private ExposureIncident()
    {
    }

    public static ExposureIncident Create(
        Guid employeeId, ExposureType exposureType, DateTimeOffset incidentDateTime, string description,
        string? sourceDetails, string immediateActionTaken, string? reportedBy)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        if (string.IsNullOrWhiteSpace(immediateActionTaken))
            throw new ArgumentException("Immediate action taken is required.", nameof(immediateActionTaken));

        return new ExposureIncident
        {
            EmployeeId = employeeId,
            ExposureType = exposureType,
            IncidentDateTime = incidentDateTime,
            Description = description.Trim(),
            SourceDetails = string.IsNullOrWhiteSpace(sourceDetails) ? null : sourceDetails.Trim(),
            ImmediateActionTaken = immediateActionTaken.Trim(),
            ReportedBy = string.IsNullOrWhiteSpace(reportedBy) ? null : reportedBy.Trim(),
            Status = ExposureIncidentStatus.Reported
        };
    }

    public void RecordAssessment(string? assessmentNotes, bool prophylaxisGiven, string? prophylaxisDetails, DateTimeOffset assessedAt)
    {
        if (Status != ExposureIncidentStatus.Reported)
            throw new InvalidOperationException("Only a reported incident can have its initial assessment recorded.");

        if (prophylaxisGiven && string.IsNullOrWhiteSpace(prophylaxisDetails))
            throw new ArgumentException("Prophylaxis details are required when prophylaxis was given.", nameof(prophylaxisDetails));

        AssessmentNotes = string.IsNullOrWhiteSpace(assessmentNotes) ? null : assessmentNotes.Trim();
        ProphylaxisGiven = prophylaxisGiven;
        ProphylaxisDetails = prophylaxisGiven ? prophylaxisDetails!.Trim() : null;
        AssessedAt = assessedAt;
        Status = ExposureIncidentStatus.UnderManagement;
    }

    public void ApplyWorkRestriction(string details, DateOnly startDate, DateOnly? endDate)
    {
        if (Status != ExposureIncidentStatus.UnderManagement)
            throw new InvalidOperationException("Only an incident under management can have a work restriction applied.");

        if (string.IsNullOrWhiteSpace(details))
            throw new ArgumentException("Restriction details are required.", nameof(details));

        if (endDate is not null && endDate < startDate)
            throw new ArgumentException("Restriction end date cannot be before the start date.", nameof(endDate));

        WorkRestrictionApplied = true;
        WorkRestrictionDetails = details.Trim();
        WorkRestrictionStartDate = startDate;
        WorkRestrictionEndDate = endDate;
    }

    public void LiftWorkRestriction()
    {
        if (!WorkRestrictionApplied)
            throw new InvalidOperationException("No work restriction is currently applied to this incident.");

        WorkRestrictionApplied = false;
    }

    public void ClearForDuty(string clearedBy, DateTimeOffset clearedAt)
    {
        if (Status != ExposureIncidentStatus.UnderManagement)
            throw new InvalidOperationException("Only an incident under management can be cleared.");

        if (string.IsNullOrWhiteSpace(clearedBy))
            throw new ArgumentException("Cleared-by is required.", nameof(clearedBy));

        ClearedBy = clearedBy.Trim();
        ClearedAt = clearedAt;
    }

    public void Close(string? closureNotes, bool hasPendingFollowUpTests, DateTimeOffset closedAt)
    {
        if (Status != ExposureIncidentStatus.UnderManagement)
            throw new InvalidOperationException("Only an incident under management can be closed.");

        if (ClearedAt is null)
            throw new InvalidOperationException("This incident must be cleared for duty before it can be closed.");

        if (hasPendingFollowUpTests)
            throw new InvalidOperationException("Cannot close an incident while a follow-up test result is still pending.");

        ClosureNotes = string.IsNullOrWhiteSpace(closureNotes) ? null : closureNotes.Trim();
        ClosedAt = closedAt;
        Status = ExposureIncidentStatus.Closed;
    }
}
