namespace GreenLand.Application.Features.Hr.Workflows.Runtime;

/// <summary>What <see cref="IWorkflowRuntime.DecideAsync"/> did to the workflow instance as a whole, so the
/// calling module's own handler (e.g. <c>ApproveCompensationChangeRequestCommandHandler</c>) knows whether
/// to perform its entity-specific "what does final approval actually DO" completion work.</summary>
public enum WorkflowDecisionOutcome
{
    /// <summary>The instance is still running -- either more steps remain, or a Parallel-mode step's quorum
    /// hasn't been met yet.</summary>
    StillPending,

    Approved,

    Rejected,

    ReturnedForModification
}
