namespace GreenLand.Application.Features.Hr.Workflows.Definitions.DTOs;

public sealed record WorkflowStepDefinitionDto(
    Guid Id,
    int StepOrder,
    string Name,
    string ApprovalMode,
    int MinApprovalsRequired,
    string ApproverSourceType,
    string? ApproverRoleCode,
    Guid? ApproverUserId,
    int? ManagerHierarchyLevel,
    int? SlaHours,
    string? ConditionJson,
    string ConditionEffect);
