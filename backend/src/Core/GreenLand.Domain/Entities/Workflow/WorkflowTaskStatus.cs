namespace GreenLand.Domain.Entities.Workflow;

public enum WorkflowTaskStatus
{
    Assigned = 1,
    Claimed = 2,
    Completed = 3,
    Cancelled = 4,
    Expired = 5,
}
