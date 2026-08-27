namespace GreenLand.Domain.Entities.Workflow;

public enum WorkflowStepType
{
    Approval = 1,
    HumanTask = 2,
    Condition = 3,
    Notification = 4,
    Timer = 5,
    Terminal = 6,
}
