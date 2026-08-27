namespace GreenLand.Domain.Entities.Workflow;

public enum WorkflowDeliveryStatus
{
    Pending = 1,
    SentToProvider = 2,
    Failed = 3,
    Suppressed = 4,
    DeadLettered = 5,
}
