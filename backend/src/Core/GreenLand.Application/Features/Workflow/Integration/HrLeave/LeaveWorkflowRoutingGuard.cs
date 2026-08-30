using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Integration.HrLeave;

/// <summary>
/// Prevents the two leave-decision paths (HR's own Approve/Reject commands and the shared workflow
/// platform's task outcome) from racing each other on the same request. Once
/// <see cref="StartLeaveApprovalWorkflowHandler"/> has actually started a platform instance for a leave
/// request, that instance is the sole owner of the decision until it reaches a terminal state -- HR's own
/// approve/reject handlers must defer to it instead of also accepting a direct decision, which would
/// otherwise leave the platform's task orphaned (or double-apply the outcome). Requests for which no
/// instance was ever started (no published definition, or an unroutable manager chain) are unaffected:
/// HR's own screens remain the only path for those, exactly as <see cref="StartLeaveApprovalWorkflowHandler"/>
/// intends.
/// </summary>
public static class LeaveWorkflowRoutingGuard
{
    public static Task<bool> IsRoutedThroughPlatformAsync(
        IApplicationDbContext dbContext, Guid leaveRequestId, CancellationToken cancellationToken)
    {
        var sourceEntityId = leaveRequestId.ToString();

        return dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(
            i => i.DefinitionCode == HrLeaveWorkflowCodes.DefinitionCode
                && i.SourceEntityId == sourceEntityId
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting),
            cancellationToken);
    }

    /// <summary>The <see cref="WorkflowInstance.SourceEntityId"/> (leave request id, as a string) of every
    /// leave request currently owned by an active platform instance -- for excluding them from HR-local
    /// "pending approval" lists (MSS's approvals tab, the leave-requests admin screen), whose Approve/Reject
    /// actions <see cref="IsRoutedThroughPlatformAsync"/> would refuse for exactly these requests.</summary>
    public static IQueryable<string> ActiveLeaveRequestSourceIds(IApplicationDbContext dbContext) =>
        dbContext.PlatformWorkflowInstances.AsNoTracking()
            .Where(i => i.DefinitionCode == HrLeaveWorkflowCodes.DefinitionCode
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting))
            .Select(i => i.SourceEntityId);
}
