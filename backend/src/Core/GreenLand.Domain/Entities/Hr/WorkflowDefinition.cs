using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// The Generic Workflow Engine's configurable approval chain (spec §100) -- replaces the fixed,
/// hardcoded per-module stage enum + audit-trail-entity shape every prior approval-chain module in this
/// codebase used (<see cref="PrivilegeApprovalStage"/>/<see cref="PrivilegeApproval"/>, the old
/// <c>CompensationApprovalStage</c>/<c>CompensationChangeRequestApproval</c>, etc.). One definition, looked
/// up by <see cref="Key"/>, drives every <see cref="WorkflowInstance"/> for a given entity type.
/// <see cref="Key"/> is the stable contract a module's command handlers call
/// <c>IWorkflowRuntime.StartAsync</c> with (e.g. "CompensationChangeRequest.Approval") -- unrelated to the
/// definition's own <see cref="Id"/>, which changes every time an admin retires one version and publishes
/// another. A definition starts unpublished (<see cref="IsActive"/> = false) so its steps can be built up
/// with <see cref="AddStep"/>/<see cref="RemoveStep"/> before anything can run against it; once
/// <see cref="Activate"/>d its steps are immutable (running/completed instances may already reference them) --
/// to change a workflow, <see cref="Deactivate"/> it and create a new definition with the same
/// <see cref="Key"/> rather than editing history out from under past decisions. Enforcing "only one active
/// definition per Key" needs a repository query, so that invariant lives in
/// <c>ActivateWorkflowDefinitionCommandHandler</c>, not here.
/// </summary>
public sealed class WorkflowDefinition : AuditableEntity
{
    public string Key { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public string EntityType { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private readonly List<WorkflowStepDefinition> _steps = [];

    public IReadOnlyList<WorkflowStepDefinition> Steps => _steps.OrderBy(s => s.StepOrder).ToList();

    private WorkflowDefinition()
    {
    }

    public static WorkflowDefinition Create(string key, string name, string? description, string entityType)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Workflow key is required.", nameof(key));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Workflow name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("Entity type is required.", nameof(entityType));

        return new WorkflowDefinition
        {
            Key = key.Trim(),
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            EntityType = entityType.Trim(),
            IsActive = false
        };
    }

    public WorkflowStepDefinition AddStep(
        int stepOrder,
        string name,
        WorkflowApprovalMode approvalMode,
        int minApprovalsRequired,
        WorkflowApproverSourceType approverSourceType,
        string? approverRoleCode,
        Guid? approverUserId,
        int? managerHierarchyLevel,
        int? slaHours,
        string? conditionJson,
        WorkflowStepConditionEffect conditionEffect)
    {
        if (IsActive)
            throw new InvalidOperationException("Cannot add a step to a published workflow definition. Deactivate it and create a new definition instead.");

        if (_steps.Any(s => s.StepOrder == stepOrder))
            throw new InvalidOperationException($"Step order {stepOrder} is already used by another step on this definition.");

        var step = WorkflowStepDefinition.Create(
            Id, stepOrder, name, approvalMode, minApprovalsRequired, approverSourceType,
            approverRoleCode, approverUserId, managerHierarchyLevel, slaHours, conditionJson, conditionEffect);

        _steps.Add(step);

        return step;
    }

    public void RemoveStep(Guid stepId)
    {
        if (IsActive)
            throw new InvalidOperationException("Cannot remove a step from a published workflow definition. Deactivate it and create a new definition instead.");

        if (_steps.All(s => s.Id != stepId))
            throw new InvalidOperationException($"Step '{stepId}' does not belong to this workflow definition.");

        _steps.RemoveAll(s => s.Id == stepId);
    }

    /// <summary>Whether this definition has at least one step, and whether another definition with the
    /// same <see cref="Key"/> is already active, both need a DB query -- checked by
    /// <c>ActivateWorkflowDefinitionCommandHandler</c> before calling this, the same "DB-dependent
    /// invariants belong in the handler" split <see cref="OrgUnit.Move"/> already established.</summary>
    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
