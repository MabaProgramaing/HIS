using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Integration.HrPayroll;

/// <summary>Mirrors <c>LeaveWorkflowRoutingGuard</c>: prevents HR's own direct Approve/Reject commands from
/// racing the shared workflow platform's task outcome once a platform instance owns a payroll run's
/// decision. Passes for <see cref="ApplyPayrollWorkflowOutcomeHandler"/>'s own replayed calls (the instance
/// is already terminal by then) while blocking a direct decision while the instance is still active.</summary>
public static class PayrollWorkflowRoutingGuard
{
    public static Task<bool> IsRoutedThroughPlatformAsync(
        IApplicationDbContext dbContext, Guid payrollRunId, CancellationToken cancellationToken)
    {
        var sourceEntityId = payrollRunId.ToString();

        return dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(
            i => i.DefinitionCode == HrPayrollWorkflowCodes.DefinitionCode
                && i.SourceEntityId == sourceEntityId
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting),
            cancellationToken);
    }
}
