using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Integration.HrExpenseClaim;

/// <summary>Mirrors <c>RequisitionWorkflowRoutingGuard</c>: prevents HR's own direct Approve/Reject commands
/// from racing the shared workflow platform's task outcome once a platform instance owns an expense claim's
/// decision.</summary>
public static class ExpenseClaimWorkflowRoutingGuard
{
    public static Task<bool> IsRoutedThroughPlatformAsync(
        IApplicationDbContext dbContext, Guid expenseClaimId, CancellationToken cancellationToken)
    {
        var sourceEntityId = expenseClaimId.ToString();

        return dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(
            i => i.DefinitionCode == HrExpenseClaimWorkflowCodes.DefinitionCode
                && i.SourceEntityId == sourceEntityId
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting),
            cancellationToken);
    }
}
