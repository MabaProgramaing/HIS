namespace GreenLand.Domain.Entities.Hr;

/// <summary>The spec §102 notification catalog, plus <see cref="WorkflowStepEscalated"/> for the
/// Escalation Engine's own use (spec §103) -- an escalated workflow step is a form of "action overdue"
/// event that doesn't fit any of the other named types.</summary>
public enum NotificationType
{
    CredentialExpiring = 1,
    ContractExpiring = 2,
    TrainingExpiring = 3,
    LeaveApproved = 4,
    LeaveRejected = 5,
    RosterPublished = 6,
    RosterChanged = 7,
    ShiftStarting = 8,
    PayrollAvailable = 9,
    ProbationEnding = 10,
    PerformanceReviewDue = 11,
    MandatoryTaskOverdue = 12,
    WorkflowStepEscalated = 13,
    WorkAuthorizationExpiring = 14
}
