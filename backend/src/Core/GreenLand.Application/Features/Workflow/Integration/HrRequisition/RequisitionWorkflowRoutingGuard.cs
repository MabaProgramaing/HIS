using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Integration.HrRequisition;

/// <summary>Mirrors <c>LeaveWorkflowRoutingGuard</c>: prevents HR's own direct Approve/Reject commands from
/// racing the shared workflow platform's task outcome once a platform instance owns a requisition's
/// decision.</summary>
public static class RequisitionWorkflowRoutingGuard
{
    public static Task<bool> IsRoutedThroughPlatformAsync(
        IApplicationDbContext dbContext, Guid requisitionId, CancellationToken cancellationToken)
    {
        var sourceEntityId = requisitionId.ToString();

        return dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(
            i => i.DefinitionCode == HrRequisitionWorkflowCodes.DefinitionCode
                && i.SourceEntityId == sourceEntityId
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting),
            cancellationToken);
    }
}
