namespace GreenLand.Domain.Entities.Hr;

/// <summary>What happens when a <see cref="WorkflowStepDefinition.ConditionJson"/> tree evaluates true as the
/// engine is about to enter that step -- e.g. "skip Finance Review when ProposedSalary &lt; 5000".</summary>
public enum WorkflowStepConditionEffect
{
    /// <summary><see cref="WorkflowStepDefinition.ConditionJson"/> is ignored; always a normal human step.</summary>
    None = 0,

    /// <summary>Condition true -> mark the step Skipped and move on without any human decision.</summary>
    Skip = 1,

    /// <summary>Condition true -> mark the step Approved automatically (no <see cref="WorkflowStepDecision"/> row, since no human decided).</summary>
    AutoApprove = 2,

    /// <summary>Condition true -> mark the step Rejected automatically and end the whole workflow instance as Rejected.</summary>
    AutoReject = 3
}
