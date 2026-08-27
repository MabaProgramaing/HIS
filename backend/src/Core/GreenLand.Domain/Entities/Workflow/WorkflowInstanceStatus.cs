namespace GreenLand.Domain.Entities.Workflow;

public enum WorkflowInstanceStatus
{
    Running = 1,
    Waiting = 2,
    Completed = 3,
    Rejected = 4,
    Cancelled = 5,
    Failed = 6,
}
