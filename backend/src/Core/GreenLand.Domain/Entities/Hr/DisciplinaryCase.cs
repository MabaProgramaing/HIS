using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A disciplinary case (spec §80): Incident → Investigation → Hearing → Decision → Closure. One or more
/// <see cref="DisciplinaryAction"/> child rows (Warning/Action, each independently HR-approved and
/// appealable) are added once a decision is on record; <see cref="Close"/> refuses to close while any
/// action is still open (Proposed/HrApproved/Appealed), the same "caller pre-checks and passes the answer
/// in" shape <see cref="PerformanceImprovementPlan.Close"/> established for objectives.
/// </summary>
public sealed class DisciplinaryCase : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public string ReportedBy { get; private set; } = null!;

    public DateOnly IncidentDate { get; private set; }

    public string Description { get; private set; } = null!;

    public DisciplinarySeverity Severity { get; private set; }

    public Guid? InvestigatorId { get; private set; }

    public DisciplinaryCaseStatus Status { get; private set; }

    public DateOnly? HearingDate { get; private set; }

    public string? HearingNotes { get; private set; }

    public string? DecisionSummary { get; private set; }

    public DateOnly? DecisionDate { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? ClosureNotes { get; private set; }

    private DisciplinaryCase()
    {
    }

    public static DisciplinaryCase Create(
        Guid employeeId, string reportedBy, DateOnly incidentDate, string description, DisciplinarySeverity severity)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(reportedBy))
            throw new ArgumentException("Reported-by is required.", nameof(reportedBy));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        return new DisciplinaryCase
        {
            EmployeeId = employeeId,
            ReportedBy = reportedBy.Trim(),
            IncidentDate = incidentDate,
            Description = description.Trim(),
            Severity = severity,
            Status = DisciplinaryCaseStatus.Reported
        };
    }

    public void StartInvestigation(Guid investigatorId)
    {
        if (Status != DisciplinaryCaseStatus.Reported)
            throw new InvalidOperationException("Only a reported case can move into investigation.");

        if (investigatorId == Guid.Empty)
            throw new ArgumentException("Investigator is required.", nameof(investigatorId));

        InvestigatorId = investigatorId;
        Status = DisciplinaryCaseStatus.UnderInvestigation;
    }

    public void ScheduleHearing(DateOnly hearingDate, string? hearingNotes)
    {
        if (Status != DisciplinaryCaseStatus.UnderInvestigation)
            throw new InvalidOperationException("Only a case under investigation can have a hearing scheduled.");

        HearingDate = hearingDate;
        HearingNotes = string.IsNullOrWhiteSpace(hearingNotes) ? null : hearingNotes.Trim();
        Status = DisciplinaryCaseStatus.HearingScheduled;
    }

    public void RecordDecision(string decisionSummary, DateOnly decisionDate)
    {
        if (Status != DisciplinaryCaseStatus.HearingScheduled)
            throw new InvalidOperationException("Only a case with a scheduled hearing can have a decision recorded.");

        if (string.IsNullOrWhiteSpace(decisionSummary))
            throw new ArgumentException("Decision summary is required.", nameof(decisionSummary));

        DecisionSummary = decisionSummary.Trim();
        DecisionDate = decisionDate;
        Status = DisciplinaryCaseStatus.DecisionMade;
    }

    public void Close(string? closureNotes, bool hasOpenActions, DateTimeOffset closedAt)
    {
        if (Status != DisciplinaryCaseStatus.DecisionMade)
            throw new InvalidOperationException("Only a case with a recorded decision can be closed.");

        if (hasOpenActions)
            throw new InvalidOperationException("Cannot close a case while an action is still awaiting HR approval, issuance, or appeal resolution.");

        Status = DisciplinaryCaseStatus.Closed;
        ClosureNotes = string.IsNullOrWhiteSpace(closureNotes) ? null : closureNotes.Trim();
        ClosedAt = closedAt;
    }
}
