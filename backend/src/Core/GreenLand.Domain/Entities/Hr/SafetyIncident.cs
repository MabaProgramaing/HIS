using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A workplace safety incident (spec §85): Reported → UnderInvestigation → ActionTaken → Closed, tracking
/// Root Cause / Corrective Actions / Preventive Actions / Return to Work. Kept as an independent entity
/// from <see cref="ExposureIncident"/> rather than sharing a table -- this codebase never uses EF table-per-
/// hierarchy inheritance anywhere (confirmed by search), and the two entities' field lists genuinely differ
/// (this one is facility/location-centric with investigation/root-cause tracking; exposure incidents are
/// clinical-follow-up-centric). Spec §85 itself lists "Exposure Incident" as one of the workplace-safety
/// incident types it covers, so <see cref="LinkedExposureIncidentId"/> lets a safety incident of that type
/// point at the real <see cref="ExposureIncident"/> record carrying the clinical detail, instead of
/// duplicating those fields here.
/// </summary>
public sealed class SafetyIncident : AuditableEntity
{
    public Guid FacilityId { get; private set; }

    public Guid? OrgUnitId { get; private set; }

    public Guid ReportedByEmployeeId { get; private set; }

    public Guid? InjuredEmployeeId { get; private set; }

    public SafetyIncidentType IncidentType { get; private set; }

    public SafetyIncidentSeverity Severity { get; private set; }

    public DateTimeOffset IncidentDateTime { get; private set; }

    public string? Location { get; private set; }

    public string Description { get; private set; } = null!;

    public Guid? LinkedExposureIncidentId { get; private set; }

    public SafetyIncidentStatus Status { get; private set; }

    public Guid? InvestigatorId { get; private set; }

    public string? RootCause { get; private set; }

    public string? CorrectiveActions { get; private set; }

    public string? PreventiveActions { get; private set; }

    public DateTimeOffset? ActionsTakenAt { get; private set; }

    public DateOnly? ReturnToWorkDate { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? ClosureNotes { get; private set; }

    private SafetyIncident()
    {
    }

    public static SafetyIncident Create(
        Guid facilityId, Guid? orgUnitId, Guid reportedByEmployeeId, Guid? injuredEmployeeId,
        SafetyIncidentType incidentType, SafetyIncidentSeverity severity, DateTimeOffset incidentDateTime,
        string? location, string description, Guid? linkedExposureIncidentId)
    {
        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (reportedByEmployeeId == Guid.Empty)
            throw new ArgumentException("Reporting employee is required.", nameof(reportedByEmployeeId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        if (linkedExposureIncidentId is not null && incidentType != SafetyIncidentType.ExposureIncident)
            throw new ArgumentException("A linked exposure incident only applies to the ExposureIncident incident type.", nameof(linkedExposureIncidentId));

        return new SafetyIncident
        {
            FacilityId = facilityId,
            OrgUnitId = orgUnitId,
            ReportedByEmployeeId = reportedByEmployeeId,
            InjuredEmployeeId = injuredEmployeeId,
            IncidentType = incidentType,
            Severity = severity,
            IncidentDateTime = incidentDateTime,
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
            Description = description.Trim(),
            LinkedExposureIncidentId = linkedExposureIncidentId,
            Status = SafetyIncidentStatus.Reported
        };
    }

    public void StartInvestigation(Guid investigatorId)
    {
        if (Status != SafetyIncidentStatus.Reported)
            throw new InvalidOperationException("Only a reported incident can move into investigation.");

        if (investigatorId == Guid.Empty)
            throw new ArgumentException("Investigator is required.", nameof(investigatorId));

        InvestigatorId = investigatorId;
        Status = SafetyIncidentStatus.UnderInvestigation;
    }

    public void RecordActionsTaken(string rootCause, string correctiveActions, string? preventiveActions, DateTimeOffset actionsTakenAt)
    {
        if (Status != SafetyIncidentStatus.UnderInvestigation)
            throw new InvalidOperationException("Only an incident under investigation can have its actions recorded.");

        if (string.IsNullOrWhiteSpace(rootCause))
            throw new ArgumentException("Root cause is required.", nameof(rootCause));

        if (string.IsNullOrWhiteSpace(correctiveActions))
            throw new ArgumentException("Corrective actions are required.", nameof(correctiveActions));

        RootCause = rootCause.Trim();
        CorrectiveActions = correctiveActions.Trim();
        PreventiveActions = string.IsNullOrWhiteSpace(preventiveActions) ? null : preventiveActions.Trim();
        ActionsTakenAt = actionsTakenAt;
        Status = SafetyIncidentStatus.ActionTaken;
    }

    public void RecordReturnToWork(DateOnly returnToWorkDate)
    {
        if (InjuredEmployeeId is null)
            throw new InvalidOperationException("Only an incident with an injured employee can record a return-to-work date.");

        if (Status == SafetyIncidentStatus.Closed)
            throw new InvalidOperationException("Cannot record a return-to-work date on a closed incident.");

        ReturnToWorkDate = returnToWorkDate;
    }

    public void Close(string? closureNotes, DateTimeOffset closedAt)
    {
        if (Status != SafetyIncidentStatus.ActionTaken)
            throw new InvalidOperationException("Only an incident with recorded corrective actions can be closed.");

        ClosureNotes = string.IsNullOrWhiteSpace(closureNotes) ? null : closureNotes.Trim();
        ClosedAt = closedAt;
        Status = SafetyIncidentStatus.Closed;
    }
}
