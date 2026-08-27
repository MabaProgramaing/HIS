namespace GreenLand.Application.Common.Constants;

/// <summary>Event type codes for the append-only workflow process trail (spec §51).</summary>
public static class WorkflowAuditEventTypes
{
    public const string WorkflowStarted = "WorkflowStarted";
    public const string StepActivated = "StepActivated";
    public const string ApproverResolved = "ApproverResolved";
    public const string TaskCreated = "TaskCreated";
    public const string TaskCancelled = "TaskCancelled";
    public const string TaskClaimed = "TaskClaimed";
    public const string TaskReassigned = "TaskReassigned";
    public const string CommentAdded = "CommentAdded";
    public const string DecisionRecorded = "DecisionRecorded";
    public const string StepCompleted = "StepCompleted";
    public const string NotificationCreated = "NotificationCreated";
    public const string TimerScheduled = "TimerScheduled";
    public const string TimerFired = "TimerFired";
    public const string SlaReminderSent = "SlaReminderSent";
    public const string EscalationTriggered = "EscalationTriggered";
    public const string DelegationApplied = "DelegationApplied";
    public const string WorkflowCompleted = "WorkflowCompleted";
    public const string WorkflowRejected = "WorkflowRejected";
    public const string WorkflowCancelled = "WorkflowCancelled";
    public const string WorkflowFailed = "WorkflowFailed";
}
