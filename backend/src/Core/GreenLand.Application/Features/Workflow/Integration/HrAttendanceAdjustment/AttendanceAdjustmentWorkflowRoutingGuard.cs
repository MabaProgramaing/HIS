using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Integration.HrAttendanceAdjustment;

/// <summary>Mirrors <c>RequisitionWorkflowRoutingGuard</c>: prevents HR's own direct Approve/Reject commands
/// from racing the shared workflow platform's task outcome once a platform instance owns an attendance
/// adjustment request's decision.</summary>
public static class AttendanceAdjustmentWorkflowRoutingGuard
{
    public static Task<bool> IsRoutedThroughPlatformAsync(
        IApplicationDbContext dbContext, Guid attendanceAdjustmentRequestId, CancellationToken cancellationToken)
    {
        var sourceEntityId = attendanceAdjustmentRequestId.ToString();

        return dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(
            i => i.DefinitionCode == HrAttendanceAdjustmentWorkflowCodes.DefinitionCode
                && i.SourceEntityId == sourceEntityId
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting),
            cancellationToken);
    }

    /// <summary>The <see cref="WorkflowInstance.SourceEntityId"/> (attendance adjustment request id, as a
    /// string) of every request currently owned by an active platform instance -- for excluding them from
    /// MSS's pending-approvals list, whose Approve/Reject actions <see cref="IsRoutedThroughPlatformAsync"/>
    /// would refuse for exactly these requests (mirrors <c>LeaveWorkflowRoutingGuard.ActiveLeaveRequestSourceIds</c>).</summary>
    public static IQueryable<string> ActiveRequestSourceIds(IApplicationDbContext dbContext) =>
        dbContext.PlatformWorkflowInstances.AsNoTracking()
            .Where(i => i.DefinitionCode == HrAttendanceAdjustmentWorkflowCodes.DefinitionCode
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting))
            .Select(i => i.SourceEntityId);
}
