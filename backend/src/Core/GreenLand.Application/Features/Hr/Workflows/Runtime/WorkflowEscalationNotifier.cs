using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime;

/// <summary>
/// Shared "who gets told about an escalated step, and what do we say" logic for the Escalation Engine
/// (spec §103) -- factored into one static method (the same "plain reusable class" shape as
/// <c>LeaveLedgerPoster</c>) so both the admin-triggered <c>EvaluateSlaBreachesCommandHandler</c> and the
/// scheduled <c>WorkflowEscalationNotificationJob</c> dispatch the exact same notifications, rather than
/// the manual trigger silently sending fewer than the automatic one.
/// </summary>
public static class WorkflowEscalationNotifier
{
    /// <summary>
    /// This codebase has no configurable per-workflow escalation chain (spec §103's own chain ends at
    /// "Higher Authority"); the honest, simple interpretation for this pass is that the escalated-to
    /// "Higher Authority" is every employee holding this single Administrator role, not a fabricated
    /// configurable chain nobody has asked to build yet -- the same kind of honest best-effort choice
    /// <see cref="WorkflowRuntimeService"/>'s DepartmentHead resolution already documents for itself.
    /// </summary>
    private const string HigherAuthorityRoleName = "Administrator";

    public static async Task NotifyEscalatedStepsAsync(
        IReadOnlyList<Guid> escalatedStepInstanceIds,
        IWorkflowRuntime workflowRuntime,
        IApplicationDbContext dbContext,
        INotificationService notificationService,
        IDateTimeProvider dateTimeProvider,
        CancellationToken cancellationToken)
    {
        if (escalatedStepInstanceIds.Count == 0)
            return;

        var higherAuthorityEmployeeIds = await workflowRuntime.GetEmployeeIdsInRoleAsync(HigherAuthorityRoleName, cancellationToken);
        var now = dateTimeProvider.UtcNow;

        foreach (var stepInstanceId in escalatedStepInstanceIds)
        {
            var details = await (
                from si in dbContext.WorkflowStepInstances.AsNoTracking()
                where si.Id == stepInstanceId
                join sd in dbContext.WorkflowStepDefinitions.AsNoTracking() on si.WorkflowStepDefinitionId equals sd.Id
                join wi in dbContext.WorkflowInstances.AsNoTracking() on si.WorkflowInstanceId equals wi.Id
                join wd in dbContext.WorkflowDefinitions.AsNoTracking() on wi.WorkflowDefinitionId equals wd.Id
                select new { StepName = sd.Name, WorkflowName = wd.Name, si.SlaDueAt })
                .FirstOrDefaultAsync(cancellationToken);

            if (details is null)
                continue;

            var body = details.SlaDueAt is { } dueAt && now > dueAt
                ? $"The '{details.StepName}' step of the '{details.WorkflowName}' workflow is overdue by {FormatOverdue(now - dueAt)} (SLA was due {dueAt:u})."
                : $"The '{details.StepName}' step of the '{details.WorkflowName}' workflow is overdue.";

            var approverEmployeeIds = await workflowRuntime.GetEligibleApproverEmployeeIdsAsync(stepInstanceId, cancellationToken);
            var recipients = approverEmployeeIds.Concat(higherAuthorityEmployeeIds).Distinct();

            foreach (var recipientEmployeeId in recipients)
            {
                await notificationService.NotifyAsync(
                    recipientEmployeeId, NotificationType.WorkflowStepEscalated, "An approval is overdue", body, sendEmail: true,
                    "WorkflowStepInstance", stepInstanceId, cancellationToken);
            }
        }
    }

    private static string FormatOverdue(TimeSpan span)
    {
        if (span.TotalDays >= 1)
            return $"{(int)span.TotalDays}d {span.Hours}h";

        if (span.TotalHours >= 1)
            return $"{(int)span.TotalHours}h {span.Minutes}m";

        return $"{Math.Max(0, (int)span.TotalMinutes)}m";
    }
}
