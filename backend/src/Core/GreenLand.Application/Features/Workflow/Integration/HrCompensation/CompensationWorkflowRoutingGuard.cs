using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Integration.HrCompensation;

/// <summary>
/// Mirrors <c>LeaveWorkflowRoutingGuard</c> exactly: prevents HR's own direct Approve/Reject/Cancel commands
/// from racing the shared workflow platform's task outcome once a platform instance actually owns a
/// compensation change request's decision. The check passes for
/// <see cref="ApplyCompensationWorkflowOutcomeHandler"/>'s own call (the instance is already terminal by
/// then) while blocking a direct decision while the instance is still active. Requests for which no instance
/// was ever started (no linked manager, etc.) are unaffected -- HR's own screens remain the only path.
/// </summary>
public static class CompensationWorkflowRoutingGuard
{
    public static Task<bool> IsRoutedThroughPlatformAsync(
        IApplicationDbContext dbContext, Guid compensationChangeRequestId, CancellationToken cancellationToken)
    {
        var sourceEntityId = compensationChangeRequestId.ToString();

        return dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(
            i => i.DefinitionCode == HrCompensationWorkflowCodes.DefinitionCode
                && i.SourceEntityId == sourceEntityId
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting),
            cancellationToken);
    }
}
