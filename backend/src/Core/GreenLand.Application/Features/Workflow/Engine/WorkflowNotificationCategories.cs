namespace GreenLand.Application.Features.Workflow.Engine;

/// <summary>The platform's notification categories — the dimension user preferences apply to (spec §35).</summary>
public static class WorkflowNotificationCategories
{
    public const string TaskAssigned = "task-assigned";
    public const string WorkflowOutcome = "workflow-outcome";
    public const string WorkflowStep = "workflow-step";
    public const string SlaReminder = "sla-reminder";
    public const string Escalation = "escalation";

    public static readonly IReadOnlyList<string> All =
        [TaskAssigned, WorkflowOutcome, WorkflowStep, SlaReminder, Escalation];
}
