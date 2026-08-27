using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Common.Services;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime;

public sealed class WorkflowRuntimeService(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IWorkflowRuntime
{
    public async Task<Result<Guid>> StartAsync(
        string workflowKey, string entityType, Guid entityId, Guid requesterEmployeeId,
        IReadOnlyDictionary<string, object?> contextData, CancellationToken cancellationToken)
    {
        var definition = await dbContext.WorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Key == workflowKey && d.IsActive, cancellationToken);

        if (definition is null)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Workflow.NotConfigured",
                $"No active workflow definition is published for key '{workflowKey}'. An administrator must create and activate one before this action can be submitted."));
        }

        var orderedSteps = await dbContext.WorkflowStepDefinitions.AsNoTracking()
            .Where(s => s.WorkflowDefinitionId == definition.Id)
            .OrderBy(s => s.StepOrder)
            .ToListAsync(cancellationToken);

        if (orderedSteps.Count == 0)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Workflow.NotConfigured", $"Workflow definition '{workflowKey}' has no steps configured."));
        }

        var alreadyRunning = await dbContext.WorkflowInstances.AsNoTracking()
            .AnyAsync(i => i.EntityType == entityType && i.EntityId == entityId && i.Status == WorkflowInstanceStatus.Running, cancellationToken);

        if (alreadyRunning)
            return Result.Failure<Guid>(Error.Conflict("Workflow.AlreadyRunning", "A workflow is already running for this entity."));

        var now = dateTimeProvider.UtcNow;
        var contextJson = JsonSerializer.Serialize(contextData);

        var instance = WorkflowInstance.Create(definition.Id, entityType, entityId, requesterEmployeeId, contextJson, now);
        await unitOfWork.Repository<WorkflowInstance>().AddAsync(instance, cancellationToken);

        await AdvanceAsync(instance, orderedSteps, fromStepOrder: 0, cancellationToken);

        return Result.Success(instance.Id);
    }

    public async Task<Result<WorkflowDecisionOutcome>> DecideAsync(
        Guid workflowInstanceId, Guid approverEmployeeId, WorkflowStepDecisionType decision, string? comments, CancellationToken cancellationToken)
    {
        var instanceRepository = unitOfWork.Repository<WorkflowInstance>();
        var instance = await instanceRepository.GetByIdAsync(workflowInstanceId, cancellationToken);

        if (instance is null)
            return Result.Failure<WorkflowDecisionOutcome>(Error.NotFound("Workflow.InstanceNotFound", $"Workflow instance '{workflowInstanceId}' was not found."));

        if (instance.Status != WorkflowInstanceStatus.Running || instance.CurrentStepDefinitionId is not { } currentStepDefinitionId)
            return Result.Failure<WorkflowDecisionOutcome>(Error.Conflict("Workflow.NotRunning", "This workflow instance is not currently awaiting a decision."));

        var stepInstance = await dbContext.WorkflowStepInstances
            .Where(s => s.WorkflowInstanceId == instance.Id && s.WorkflowStepDefinitionId == currentStepDefinitionId
                && (s.Status == WorkflowStepStatus.Pending || s.Status == WorkflowStepStatus.Escalated))
            .OrderByDescending(s => s.StepOrder)
            .FirstOrDefaultAsync(cancellationToken);

        if (stepInstance is null)
            return Result.Failure<WorkflowDecisionOutcome>(Error.Conflict("Workflow.NotRunning", "This workflow instance has no pending step to decide."));

        var stepDefinition = await dbContext.WorkflowStepDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == stepInstance.WorkflowStepDefinitionId, cancellationToken);

        if (stepDefinition is null)
            return Result.Failure<WorkflowDecisionOutcome>(Error.NotFound("Workflow.StepDefinitionNotFound", "The step definition for this step no longer exists."));

        var eligible = await IsEligibleApproverAsync(stepInstance, stepDefinition, instance.RequesterEmployeeId, approverEmployeeId, cancellationToken);

        if (!eligible)
            return Result.Failure<WorkflowDecisionOutcome>(Error.Forbidden("Workflow.NotEligibleApprover", "You are not an eligible approver for this step."));

        var now = dateTimeProvider.UtcNow;

        var decisionRow = WorkflowStepDecision.Create(stepInstance.Id, approverEmployeeId, decision, comments, now);
        await unitOfWork.Repository<WorkflowStepDecision>().AddAsync(decisionRow, cancellationToken);

        switch (decision)
        {
            case WorkflowStepDecisionType.Rejected:
                stepInstance.MarkRejected(now);
                instance.Reject(comments, now);
                instanceRepository.Update(instance);
                return Result.Success(WorkflowDecisionOutcome.Rejected);

            case WorkflowStepDecisionType.ReturnedForModification:
                stepInstance.MarkRejected(now);
                instance.ReturnForModification(comments, now);
                instanceRepository.Update(instance);
                return Result.Success(WorkflowDecisionOutcome.ReturnedForModification);

            case WorkflowStepDecisionType.Approved:
            {
                // +1 for decisionRow itself: it was only just added to the change tracker above, not yet
                // flushed to the database, so a fresh DB query wouldn't see it.
                var approvalsSoFar = 1 + await dbContext.WorkflowStepDecisions.AsNoTracking()
                    .CountAsync(d => d.WorkflowStepInstanceId == stepInstance.Id && d.Decision == WorkflowStepDecisionType.Approved, cancellationToken);

                if (approvalsSoFar < stepDefinition.MinApprovalsRequired)
                    return Result.Success(WorkflowDecisionOutcome.StillPending);

                stepInstance.MarkApproved(now);

                var orderedSteps = await dbContext.WorkflowStepDefinitions.AsNoTracking()
                    .Where(s => s.WorkflowDefinitionId == instance.WorkflowDefinitionId)
                    .OrderBy(s => s.StepOrder)
                    .ToListAsync(cancellationToken);

                var outcome = await AdvanceAsync(instance, orderedSteps, stepDefinition.StepOrder, cancellationToken);
                instanceRepository.Update(instance);

                return Result.Success(outcome);
            }

            default:
                return Result.Failure<WorkflowDecisionOutcome>(Error.Validation("Workflow.InvalidDecision", "Unrecognized decision type."));
        }
    }

    public async Task<Result> CancelAsync(string entityType, Guid entityId, CancellationToken cancellationToken)
    {
        var instance = await dbContext.WorkflowInstances
            .FirstOrDefaultAsync(i => i.EntityType == entityType && i.EntityId == entityId && i.Status == WorkflowInstanceStatus.Running, cancellationToken);

        if (instance is null)
            return Result.Success();

        instance.Cancel(dateTimeProvider.UtcNow);

        return Result.Success();
    }

    public async Task<Result<Guid>> ReassignStepAsync(Guid workflowStepInstanceId, Guid newApproverEmployeeId, string? reason, CancellationToken cancellationToken)
    {
        var stepInstance = await dbContext.WorkflowStepInstances.FirstOrDefaultAsync(s => s.Id == workflowStepInstanceId, cancellationToken);

        if (stepInstance is null)
            return Result.Failure<Guid>(Error.NotFound("Workflow.StepInstanceNotFound", $"Workflow step instance '{workflowStepInstanceId}' was not found."));

        if (!await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == newApproverEmployeeId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Workflow.InvalidApprover", "The specified employee does not exist."));

        if (stepInstance.Status is not (WorkflowStepStatus.Pending or WorkflowStepStatus.Escalated))
            return Result.Failure<Guid>(Error.Conflict("Workflow.StepNotPending", "Only a pending or escalated step can be reassigned."));

        // `reason` is accepted for parity with the spec and is visible in the request payload this
        // codebase's LoggingBehavior already records for every command -- there is no dedicated
        // "admin override note" column on WorkflowStepInstance to persist it into beyond that.
        stepInstance.Reassign(newApproverEmployeeId);

        return Result.Success(stepInstance.Id);
    }

    public async Task<Result<Guid>> DelegateAsync(
        Guid delegatorEmployeeId, Guid delegateEmployeeId, DateOnly startDate, DateOnly endDate, string? reason, CancellationToken cancellationToken)
    {
        if (delegatorEmployeeId == delegateEmployeeId)
            return Result.Failure<Guid>(Error.Validation("Workflow.CannotDelegateToSelf", "An employee cannot delegate their approvals to themselves."));

        if (endDate < startDate)
            return Result.Failure<Guid>(Error.Validation("Workflow.InvalidDelegationDateRange", "End date cannot be before the start date."));

        if (!await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == delegateEmployeeId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Workflow.InvalidDelegate", "The specified delegate employee does not exist."));

        var delegation = WorkflowDelegation.Create(delegatorEmployeeId, delegateEmployeeId, startDate, endDate, reason);
        await unitOfWork.Repository<WorkflowDelegation>().AddAsync(delegation, cancellationToken);

        return Result.Success(delegation.Id);
    }

    public async Task<Result> RevokeDelegationAsync(Guid delegationId, Guid delegatorEmployeeId, CancellationToken cancellationToken)
    {
        var delegation = await dbContext.WorkflowDelegations.FirstOrDefaultAsync(d => d.Id == delegationId, cancellationToken);

        if (delegation is null)
            return Result.Failure(Error.NotFound("Workflow.DelegationNotFound", $"Delegation '{delegationId}' was not found."));

        if (delegation.DelegatorEmployeeId != delegatorEmployeeId)
            return Result.Failure(Error.Forbidden("Workflow.NotYourDelegation", "You can only revoke your own delegations."));

        if (!delegation.IsActive)
            return Result.Failure(Error.Conflict("Workflow.DelegationAlreadyInactive", "This delegation is already inactive."));

        delegation.Deactivate();

        return Result.Success();
    }

    public async Task<Result<List<PendingWorkflowApprovalDto>>> ListPendingApprovalsAsync(Guid approverEmployeeId, CancellationToken cancellationToken)
    {
        var pendingSteps = await (
            from si in dbContext.WorkflowStepInstances.AsNoTracking()
            where si.Status == WorkflowStepStatus.Pending || si.Status == WorkflowStepStatus.Escalated
            join wi in dbContext.WorkflowInstances.AsNoTracking() on si.WorkflowInstanceId equals wi.Id
            join sd in dbContext.WorkflowStepDefinitions.AsNoTracking() on si.WorkflowStepDefinitionId equals sd.Id
            join wd in dbContext.WorkflowDefinitions.AsNoTracking() on wi.WorkflowDefinitionId equals wd.Id
            select new { StepInstance = si, Instance = wi, StepDefinition = sd, DefinitionName = wd.Name })
            .ToListAsync(cancellationToken);

        var results = new List<PendingWorkflowApprovalDto>();

        foreach (var row in pendingSteps)
        {
            var eligible = await IsEligibleApproverAsync(
                row.StepInstance, row.StepDefinition, row.Instance.RequesterEmployeeId, approverEmployeeId, cancellationToken);

            if (!eligible)
                continue;

            results.Add(new PendingWorkflowApprovalDto(
                row.Instance.Id, row.StepInstance.Id, row.Instance.EntityType, row.Instance.EntityId,
                row.DefinitionName, row.StepDefinition.Name, row.StepInstance.EnteredAt, row.StepInstance.SlaDueAt));
        }

        return Result.Success(results);
    }

    public async Task<IReadOnlyList<Guid>> EvaluateSlaBreachesAsync(CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        // The SLA-elapsed check itself runs client-side, over just the Pending steps with an SLA -- SQLite
        // (used by this codebase's in-memory integration tests) cannot translate a DateTimeOffset </>
        // comparison server-side (its TEXT-based storage doesn't order correctly across differing offsets)
        // and refuses to run one rather than risk a silently wrong answer. This working set is the exact
        // same "every currently-pending step system-wide" scale ListPendingApprovalsAsync already pulls
        // into memory above, so this is not a new scalability concern.
        var pendingStepsWithSla = await dbContext.WorkflowStepInstances
            .Where(s => s.Status == WorkflowStepStatus.Pending && s.SlaDueAt != null)
            .ToListAsync(cancellationToken);

        var overdueSteps = pendingStepsWithSla.Where(s => s.SlaDueAt < now).ToList();

        if (overdueSteps.Count == 0)
            return [];

        var overdueIds = overdueSteps.Select(s => s.Id).ToList();

        var alreadyEscalatedIds = (await dbContext.WorkflowEscalationEvents.AsNoTracking()
            .Where(e => overdueIds.Contains(e.WorkflowStepInstanceId))
            .Select(e => e.WorkflowStepInstanceId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var newlyEscalated = new List<Guid>();

        foreach (var step in overdueSteps)
        {
            if (alreadyEscalatedIds.Contains(step.Id))
                continue;

            step.MarkEscalated();

            var escalationEvent = WorkflowEscalationEvent.Create(
                step.Id, now, $"SLA due at {step.SlaDueAt:O} elapsed with no decision.");

            await unitOfWork.Repository<WorkflowEscalationEvent>().AddAsync(escalationEvent, cancellationToken);

            newlyEscalated.Add(step.Id);
        }

        return newlyEscalated;
    }

    public async Task<IReadOnlyList<Guid>> GetEligibleApproverEmployeeIdsAsync(Guid workflowStepInstanceId, CancellationToken cancellationToken)
    {
        var stepInstance = await dbContext.WorkflowStepInstances.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == workflowStepInstanceId, cancellationToken);

        if (stepInstance is null)
            return [];

        var stepDefinition = await dbContext.WorkflowStepDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == stepInstance.WorkflowStepDefinitionId, cancellationToken);

        if (stepDefinition is null)
            return [];

        var instance = await dbContext.WorkflowInstances.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == stepInstance.WorkflowInstanceId, cancellationToken);

        if (instance is null)
            return [];

        var baseApprovers = await ResolveApproverPoolAsync(stepInstance, stepDefinition, instance.RequesterEmployeeId, cancellationToken);

        if (baseApprovers.Count == 0)
            return [];

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var delegates = await dbContext.WorkflowDelegations.AsNoTracking()
            .Where(d => d.IsActive && d.StartDate <= today && d.EndDate >= today && baseApprovers.Contains(d.DelegatorEmployeeId))
            .Select(d => d.DelegateEmployeeId)
            .ToListAsync(cancellationToken);

        return baseApprovers.Concat(delegates).Distinct().ToList();
    }

    public async Task<IReadOnlyList<Guid>> GetEmployeeIdsInRoleAsync(string roleName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(roleName))
            return [];

        var appUserIds = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Roles.Any(r => r.Name == roleName))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        if (appUserIds.Count == 0)
            return [];

        return await dbContext.Employees.AsNoTracking()
            .Where(e => e.UserId != null && appUserIds.Contains(e.UserId!.Value))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Enters every step after <paramref name="fromStepOrder"/> in order, resolving each one's
    /// condition (if any) before deciding whether it becomes a real Pending human step, an
    /// already-resolved Skipped/Approved step it should pass straight through, or an AutoReject that ends
    /// the whole instance -- looping until it lands on a real human step or runs out of steps (whole
    /// instance Approved). Mutates <paramref name="instance"/> in place; the caller is responsible for
    /// persisting it (either it was just added in this same unit of work, or the caller calls
    /// <c>Repository&lt;WorkflowInstance&gt;().Update(instance)</c> once afterward).</summary>
    private async Task<WorkflowDecisionOutcome> AdvanceAsync(
        WorkflowInstance instance, List<WorkflowStepDefinition> orderedSteps, int fromStepOrder, CancellationToken cancellationToken)
    {
        var contextData = DeserializeContext(instance.ContextDataJson);
        var now = dateTimeProvider.UtcNow;
        var stepInstanceRepository = unitOfWork.Repository<WorkflowStepInstance>();

        var nextStep = orderedSteps.FirstOrDefault(s => s.StepOrder > fromStepOrder);

        while (nextStep is not null)
        {
            var conditionMatches = nextStep.ConditionEffect != WorkflowStepConditionEffect.None
                && RuleConditionEvaluator.Evaluate(nextStep.ConditionJson, contextData);

            if (conditionMatches && nextStep.ConditionEffect == WorkflowStepConditionEffect.Skip)
            {
                var skipped = WorkflowStepInstance.Create(instance.Id, nextStep.Id, nextStep.StepOrder, now, slaDueAt: null);
                skipped.MarkSkipped(now);
                await stepInstanceRepository.AddAsync(skipped, cancellationToken);

                fromStepOrder = nextStep.StepOrder;
                nextStep = orderedSteps.FirstOrDefault(s => s.StepOrder > fromStepOrder);
                continue;
            }

            if (conditionMatches && nextStep.ConditionEffect == WorkflowStepConditionEffect.AutoApprove)
            {
                var autoApproved = WorkflowStepInstance.Create(instance.Id, nextStep.Id, nextStep.StepOrder, now, slaDueAt: null);
                autoApproved.MarkApproved(now);
                await stepInstanceRepository.AddAsync(autoApproved, cancellationToken);

                fromStepOrder = nextStep.StepOrder;
                nextStep = orderedSteps.FirstOrDefault(s => s.StepOrder > fromStepOrder);
                continue;
            }

            if (conditionMatches && nextStep.ConditionEffect == WorkflowStepConditionEffect.AutoReject)
            {
                var autoRejected = WorkflowStepInstance.Create(instance.Id, nextStep.Id, nextStep.StepOrder, now, slaDueAt: null);
                autoRejected.MarkRejected(now);
                await stepInstanceRepository.AddAsync(autoRejected, cancellationToken);

                instance.Reject("Automatically rejected by workflow condition.", now);
                return WorkflowDecisionOutcome.Rejected;
            }

            var slaDueAt = nextStep.SlaHours is { } hours ? now.AddHours(hours) : (DateTimeOffset?)null;
            var pendingStep = WorkflowStepInstance.Create(instance.Id, nextStep.Id, nextStep.StepOrder, now, slaDueAt);
            await stepInstanceRepository.AddAsync(pendingStep, cancellationToken);

            instance.MoveToStep(nextStep.Id);
            return WorkflowDecisionOutcome.StillPending;
        }

        instance.Approve(now);
        return WorkflowDecisionOutcome.Approved;
    }

    private async Task<bool> IsEligibleApproverAsync(
        WorkflowStepInstance stepInstance, WorkflowStepDefinition stepDefinition, Guid requesterEmployeeId, Guid callerEmployeeId, CancellationToken cancellationToken)
    {
        // A requester can never decide their own workflow step (spec §178 maker-checker) -- checked
        // up front so it also blocks a requester who received the step via delegation from a genuine
        // approver, not just one who resolved into the base pool directly.
        if (callerEmployeeId == requesterEmployeeId)
            return false;

        var baseApprovers = await ResolveApproverPoolAsync(stepInstance, stepDefinition, requesterEmployeeId, cancellationToken);

        if (baseApprovers.Count == 0)
            return false;

        if (baseApprovers.Contains(callerEmployeeId))
            return true;

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        return await dbContext.WorkflowDelegations.AsNoTracking()
            .Where(d => d.IsActive && d.DelegateEmployeeId == callerEmployeeId && d.StartDate <= today && d.EndDate >= today)
            .AnyAsync(d => baseApprovers.Contains(d.DelegatorEmployeeId), cancellationToken);
    }

    /// <summary>Resolves the raw approver pool for a step (override approver, or the configured source
    /// type) and removes the workflow's own requester from it -- a requester can never end up eligible to
    /// decide their own step, regardless of which <see cref="WorkflowApproverSourceType"/> would otherwise
    /// have placed them there (role membership, a manager-hierarchy self-loop, a department-head self-match,
    /// or a manual override naming them directly).</summary>
    private async Task<HashSet<Guid>> ResolveApproverPoolAsync(
        WorkflowStepInstance stepInstance, WorkflowStepDefinition stepDefinition, Guid requesterEmployeeId, CancellationToken cancellationToken)
    {
        var approvers = stepInstance.OverrideApproverEmployeeId is { } overrideId
            ? [overrideId]
            : await ResolveSourceApproversAsync(stepDefinition, requesterEmployeeId, cancellationToken);

        approvers.Remove(requesterEmployeeId);

        return approvers;
    }

    private async Task<HashSet<Guid>> ResolveSourceApproversAsync(WorkflowStepDefinition stepDefinition, Guid requesterEmployeeId, CancellationToken cancellationToken)
    {
        switch (stepDefinition.ApproverSourceType)
        {
            case WorkflowApproverSourceType.SpecificUser:
                return stepDefinition.ApproverUserId is { } userId ? [userId] : [];

            case WorkflowApproverSourceType.Role:
            {
                if (string.IsNullOrWhiteSpace(stepDefinition.ApproverRoleCode))
                    return [];

                var employeeIds = await GetEmployeeIdsInRoleAsync(stepDefinition.ApproverRoleCode, cancellationToken);
                return employeeIds.ToHashSet();
            }

            case WorkflowApproverSourceType.ManagerHierarchy:
            {
                var level = stepDefinition.ManagerHierarchyLevel ?? 1;
                var currentEmployeeId = requesterEmployeeId;

                for (var i = 0; i < level; i++)
                {
                    var managerId = await dbContext.Employees.AsNoTracking()
                        .Where(e => e.Id == currentEmployeeId)
                        .Select(e => e.CurrentManagerId)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (managerId is null)
                        return [];

                    currentEmployeeId = managerId.Value;
                }

                return [currentEmployeeId];
            }

            case WorkflowApproverSourceType.DepartmentHead:
            {
                // Honest best-effort resolution: this codebase's OrgUnit has no dedicated "head" field
                // yet, so the department head is derived as the employee occupying the position with no
                // internal report-to within the requester's own org unit.
                var requesterPositionId = await dbContext.Employees.AsNoTracking()
                    .Where(e => e.Id == requesterEmployeeId)
                    .Select(e => (Guid?)e.CurrentPositionId)
                    .FirstOrDefaultAsync(cancellationToken);

                if (requesterPositionId is null)
                    return [];

                var orgUnitId = await dbContext.Positions.AsNoTracking()
                    .Where(p => p.Id == requesterPositionId)
                    .Select(p => (Guid?)p.OrgUnitId)
                    .FirstOrDefaultAsync(cancellationToken);

                if (orgUnitId is null)
                    return [];

                var headPositionId = await dbContext.Positions.AsNoTracking()
                    .Where(p => p.OrgUnitId == orgUnitId && p.ReportingPositionId == null)
                    .Select(p => (Guid?)p.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (headPositionId is null)
                    return [];

                var headEmployeeId = await dbContext.Employees.AsNoTracking()
                    .Where(e => e.CurrentPositionId == headPositionId)
                    .Select(e => (Guid?)e.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                return headEmployeeId is { } id ? [id] : [];
            }

            default:
                return [];
        }
    }

    private static Dictionary<string, object?> DeserializeContext(string contextDataJson)
    {
        try
        {
            using var document = JsonDocument.Parse(contextDataJson);
            var result = new Dictionary<string, object?>();

            foreach (var property in document.RootElement.EnumerateObject())
            {
                result[property.Name] = property.Value.ValueKind switch
                {
                    JsonValueKind.Number => property.Value.TryGetDecimal(out var number) ? number : property.Value.GetDouble(),
                    JsonValueKind.String => property.Value.GetString(),
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    JsonValueKind.Null => null,
                    _ => property.Value.GetRawText()
                };
            }

            return result;
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
