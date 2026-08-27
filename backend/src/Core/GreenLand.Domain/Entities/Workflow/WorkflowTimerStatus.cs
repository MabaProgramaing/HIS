namespace GreenLand.Domain.Entities.Workflow;

public enum WorkflowTimerStatus
{
    Scheduled = 1,
    Dispatched = 2,
    Fired = 3,
    Cancelled = 4,
}
