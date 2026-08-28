using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Integration.HrPrivilege;

/// <summary>Mirrors <c>RequisitionWorkflowRoutingGuard</c>: prevents HR's own direct Approve/Reject commands
/// from racing the shared workflow platform's task outcome once a platform instance owns a privilege
/// request's decision.</summary>
public static class PrivilegeWorkflowRoutingGuard
{
    public static Task<bool> IsRoutedThroughPlatformAsync(
        IApplicationDbContext dbContext, Guid privilegeRequestId, CancellationToken cancellationToken)
    {
        var sourceEntityId = privilegeRequestId.ToString();

        return dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(
            i => i.DefinitionCode == HrPrivilegeWorkflowCodes.DefinitionCode
                && i.SourceEntityId == sourceEntityId
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting),
            cancellationToken);
    }
}
