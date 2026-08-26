namespace GreenLand.Application.Features.Hr.Workflows.Runtime;

public sealed record PendingWorkflowApprovalDto(
    Guid WorkflowInstanceId,
    Guid WorkflowStepInstanceId,
    string EntityType,
    Guid EntityId,
    string WorkflowDefinitionName,
    string StepName,
    DateTimeOffset EnteredAt,
    DateTimeOffset? SlaDueAt);
