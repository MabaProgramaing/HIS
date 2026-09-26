using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Privileges.Commands.ApprovePrivilegeRequestStage;
using GreenLand.Application.Features.Hr.Privileges.Commands.RejectPrivilegeRequest;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrPrivilege;

/// <summary>
/// The HR privilege-governance outcome seam, mirroring <see cref="Integration.HrRequisition.ApplyRequisitionWorkflowOutcomeHandler"/>:
/// the platform instance only reaches <c>Completed</c> after all five sequential stages (Credentialing
/// Officer, department head, Medical Director, Credentials Committee Chair, Medical Executive Committee
/// Chair) individually approve, so this handler replays every recorded <c>WorkflowApprovalDecision</c> for
/// the instance, in order, through <see cref="ApprovePrivilegeRequestStageCommandHandler"/> once each --
/// reproducing exactly the state trajectory five separate manual stage approvals would have produced, with
/// a real <see cref="PrivilegeApproval"/> audit row per stage. Replays never attach a
/// <see cref="CommitteeDecision"/> to the Credentials Committee / Medical Executive Committee stages -- the
/// platform has no notion of that substrate, so those two stages replay as bare single-approver decisions
/// exactly like deployments not yet using real committee tracking (see <c>ApprovePrivilegeRequestStageCommand</c>'s
/// doc comment). <see cref="IApplicationDbContext.DetachAllTracked"/> runs between replays for the same
/// reason the payroll/requisition seams need it. A rejection at any stage terminates the whole platform
/// instance immediately, so the rejected-outcome handler only ever applies one rejection.
/// </summary>
public sealed class ApplyPrivilegeWorkflowOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyPrivilegeWorkflowOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrPrivilegeWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var privilegeRequestId))
            return;

        var privilegeRequest = await dbContext.PrivilegeRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == privilegeRequestId, cancellationToken);
        if (privilegeRequest is null || privilegeRequest.Status != PrivilegeRequestStatus.PendingApproval)
        {
            logger.LogInformation(
                "Privilege request {PrivilegeRequestId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                privilegeRequestId, privilegeRequest?.Status, domainEvent.WorkflowInstanceId);
            return;
        }

        var decisions = await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => d.WorkflowInstanceId == domainEvent.WorkflowInstanceId)
            .OrderBy(d => d.Id)
            .ToListAsync(cancellationToken);

        foreach (var decision in decisions)
        {
            var approverEmployeeId = await dbContext.Employees.AsNoTracking()
                .Where(e => e.AppUserId == decision.ActorId)
                .Select(e => (Guid?)e.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (approverEmployeeId is null)
            {
                logger.LogWarning(
                    "No approver employee could be resolved for privilege request workflow {InstanceId} decision by user {ActorId}; " +
                    "outcome not fully applied -- reconcile privilege request {PrivilegeRequestId} manually.",
                    domainEvent.WorkflowInstanceId, decision.ActorId, privilegeRequestId);
                return;
            }

            try
            {
                var handler = new ApprovePrivilegeRequestStageCommandHandler(unitOfWork, dbContext, dateTimeProvider);
                var result = await handler.Handle(
                    new ApprovePrivilegeRequestStageCommand(privilegeRequestId, approverEmployeeId.Value, "Approved via the workflow platform."),
                    cancellationToken);

                if (result.IsFailure)
                {
                    logger.LogWarning("Applying the approved privilege request workflow {InstanceId} was rejected by HR: {Error}",
                        domainEvent.WorkflowInstanceId, result.FirstError.Message);
                    return;
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Applying the approved privilege request workflow {InstanceId} failed technically; reconcile privilege request {PrivilegeRequestId} manually.",
                    domainEvent.WorkflowInstanceId, privilegeRequestId);
                return;
            }
            finally
            {
                dbContext.DetachAllTracked();
            }
        }
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrPrivilegeWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var privilegeRequestId))
            return;

        var privilegeRequest = await dbContext.PrivilegeRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == privilegeRequestId, cancellationToken);
        if (privilegeRequest is null || privilegeRequest.Status != PrivilegeRequestStatus.PendingApproval)
        {
            logger.LogInformation(
                "Privilege request {PrivilegeRequestId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                privilegeRequestId, privilegeRequest?.Status, domainEvent.WorkflowInstanceId);
            return;
        }

        // Ordered by DECIDED-AT, not by Id (HIS-188). Id is a UUIDv7 whose leading 48 bits are a
        // millisecond timestamp, so ordering by it orders by creation time at millisecond resolution --
        // and two decisions recorded in the same millisecond have no defined relative order at all.
        // Harmless where the order renders a list; here it decides WHO the outcome is attributed to.
        //
        // Sorted in memory because SQLite cannot ORDER BY a DateTimeOffset (HIS-179 threw
        // NotSupportedException on exactly that). The set is one instance's decisions, so the
        // materialisation costs nothing -- the precedent is StockReservationFeature.cs:440.
        var lastDecision = (await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => d.WorkflowInstanceId == domainEvent.WorkflowInstanceId)
            .ToListAsync(cancellationToken))
            .MaxBy(d => d.DecidedAt);

        var approverEmployeeId = lastDecision is null
            ? null
            : await dbContext.Employees.AsNoTracking()
                .Where(e => e.AppUserId == lastDecision.ActorId)
                .Select(e => (Guid?)e.Id)
                .FirstOrDefaultAsync(cancellationToken);

        if (approverEmployeeId is null)
        {
            logger.LogWarning(
                "No approver employee could be resolved for privilege request workflow {InstanceId}; outcome not applied.",
                domainEvent.WorkflowInstanceId);
            return;
        }

        try
        {
            var handler = new RejectPrivilegeRequestCommandHandler(unitOfWork, dbContext, dateTimeProvider);
            var result = await handler.Handle(
                new RejectPrivilegeRequestCommand(privilegeRequestId, approverEmployeeId.Value, domainEvent.Reason ?? "Rejected via the workflow platform."),
                cancellationToken);

            if (result.IsFailure)
                logger.LogWarning("Applying the rejected privilege request workflow {InstanceId} was rejected by HR: {Error}",
                    domainEvent.WorkflowInstanceId, result.FirstError.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the rejected privilege request workflow {InstanceId} failed technically; reconcile privilege request {PrivilegeRequestId} manually.",
                domainEvent.WorkflowInstanceId, privilegeRequestId);
        }
    }
}
