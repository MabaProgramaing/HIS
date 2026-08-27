namespace GreenLand.Domain.Entities.Hr;

/// <summary>How many deciders a <see cref="WorkflowStepDefinition"/> needs before it clears -- one
/// (<see cref="Sequential"/>, the common case) or a quorum out of several eligible approvers
/// (<see cref="Parallel"/>, via <see cref="WorkflowStepDefinition.MinApprovalsRequired"/>).</summary>
public enum WorkflowApprovalMode
{
    Sequential = 1,
    Parallel = 2
}
