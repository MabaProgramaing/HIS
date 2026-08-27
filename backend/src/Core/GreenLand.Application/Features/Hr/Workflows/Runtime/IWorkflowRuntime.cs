using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime;

/// <summary>
/// The Generic Workflow Engine's runtime (spec §100) -- a plain injected Application service, not a
/// MediatR request, the same shape as <c>AttendanceRecalculationRunner</c>/<c>LeaveLedgerPoster</c>. Owns
/// step routing, approver eligibility, quorum, conditional skip/auto-decide, delegation, and SLA
/// escalation for every workflow-driven module; a module's own command handlers keep owning what
/// approval/rejection actually DOES to their entity (see <c>ApproveCompensationChangeRequestCommandHandler</c>).
/// Does not call SaveChangesAsync -- the calling command handler owns that, exactly like
/// <c>LeaveLedgerPoster</c>.
/// </summary>
public interface IWorkflowRuntime
{
    /// <summary>Starts a new instance against the active <see cref="WorkflowDefinition"/> for
    /// <paramref name="workflowKey"/>. Fails with <c>Workflow.NotConfigured</c> (never throws, never
    /// silently no-ops) when no active definition is published for that key.</summary>
    Task<Result<Guid>> StartAsync(
        string workflowKey,
        string entityType,
        Guid entityId,
        Guid requesterEmployeeId,
        IReadOnlyDictionary<string, object?> contextData,
        CancellationToken cancellationToken);

    /// <summary>Records one human decision against the instance's current step. Returns what happened to
    /// the instance as a whole so the caller can perform its own entity-specific completion work.</summary>
    Task<Result<WorkflowDecisionOutcome>> DecideAsync(
        Guid workflowInstanceId,
        Guid approverEmployeeId,
        WorkflowStepDecisionType decision,
        string? comments,
        CancellationToken cancellationToken);

    /// <summary>Cancels the running instance for this entity, if one exists -- a no-op success when none
    /// does (e.g. the owning entity was still Draft and never started one), so callers can call this
    /// unconditionally from their own Cancel handler.</summary>
    Task<Result> CancelAsync(string entityType, Guid entityId, CancellationToken cancellationToken);

    /// <summary>Admin override: the named employee becomes the ONLY eligible decider for this step
    /// instance, regardless of the step definition's configured approver source.</summary>
    Task<Result<Guid>> ReassignStepAsync(
        Guid workflowStepInstanceId, Guid newApproverEmployeeId, string? reason, CancellationToken cancellationToken);

    Task<Result<Guid>> DelegateAsync(
        Guid delegatorEmployeeId, Guid delegateEmployeeId, DateOnly startDate, DateOnly endDate, string? reason, CancellationToken cancellationToken);

    Task<Result> RevokeDelegationAsync(Guid delegationId, Guid delegatorEmployeeId, CancellationToken cancellationToken);

    /// <summary>Every Pending step instance system-wide where <paramref name="approverEmployeeId"/> is
    /// currently the eligible decider (by source resolution, active delegation, or step-level override).</summary>
    Task<Result<List<PendingWorkflowApprovalDto>>> ListPendingApprovalsAsync(Guid approverEmployeeId, CancellationToken cancellationToken);

    /// <summary>Marks every Pending step instance whose SLA has elapsed as Escalated and records one
    /// <see cref="WorkflowEscalationEvent"/> each (skipping any already escalated). Does not re-route or
    /// notify anyone itself -- see <c>WorkflowEscalationNotifier</c>, which calls this and then dispatches
    /// the actual notifications. Returns the ids of the step instances newly escalated by this call.</summary>
    Task<IReadOnlyList<Guid>> EvaluateSlaBreachesAsync(CancellationToken cancellationToken);

    /// <summary>Every employee id currently eligible to decide <paramref name="workflowStepInstanceId"/>
    /// right now -- the step's override approver if one was reassigned, else its resolved source
    /// approvers, unioned with anyone currently covering one of those approvers via an active
    /// <see cref="WorkflowDelegation"/>. The read-only counterpart to <c>IsEligibleApproverAsync</c>'s
    /// membership check, used by the Escalation Engine (spec §103) to know who to notify about an overdue
    /// step. Returns an empty list (never throws) for an unknown/orphaned step instance -- a notifier
    /// finding nobody to tell is not itself an error.</summary>
    Task<IReadOnlyList<Guid>> GetEligibleApproverEmployeeIdsAsync(Guid workflowStepInstanceId, CancellationToken cancellationToken);

    /// <summary>Every employee id currently linked to an <c>AppUser</c> holding the named role -- the same
    /// resolution a <see cref="WorkflowApproverSourceType.Role"/> step already uses internally, exposed so
    /// other callers (e.g. the Escalation Engine's "Higher Authority" = Administrator-role-holders
    /// convention) can reuse it instead of re-implementing the AppUser/Employee join.</summary>
    Task<IReadOnlyList<Guid>> GetEmployeeIdsInRoleAsync(string roleName, CancellationToken cancellationToken);
}
