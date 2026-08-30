namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// Implemented by a command that records an HR approval/rejection decision under a specific ApproverId.
/// ApproverIdentityBehavior enforces that ApproverId always equals the authenticated caller's own linked
/// employee record -- without this, any user holding the command's write permission could submit someone
/// else's employee id and have the system record that person as having approved/rejected, forging the
/// decision's audit trail (spec §33.2/§33.3 non-repudiation).
///
/// Commands reached only by a trusted in-process caller that resolves the real historical actor itself
/// -- the workflow-outcome-apply handlers replaying a WorkflowApprovalDecision.ActorId, and the MSS
/// approval wrappers resolving the acting manager -- construct the underlying handler directly and call
/// Handle() themselves, bypassing the MediatR pipeline entirely, so this check never applies to them.
/// </summary>
public interface IRequireCallerAsApprover
{
    Guid ApproverId { get; }
}
