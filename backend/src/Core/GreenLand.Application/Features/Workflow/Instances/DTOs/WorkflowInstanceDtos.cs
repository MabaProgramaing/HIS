namespace GreenLand.Application.Features.Workflow.Instances.DTOs;

public sealed record WorkflowInstanceSummaryDto(
    Guid Id,
    string DefinitionCode,
    string DefinitionName,
    string SourceModule,
    string SourceEntityType,
    string SourceEntityId,
    string Status,
    string? CurrentStepKey,
    string InitiatorUsername,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt);

public sealed record WorkflowInstanceDetailDto(
    Guid Id,
    string DefinitionCode,
    string DefinitionName,
    int DefinitionVersionNumber,
    string SourceModule,
    string SourceEntityType,
    string SourceEntityId,
    string BusinessKey,
    string Status,
    string? CurrentStepKey,
    string ContextJson,
    Guid InitiatorId,
    string InitiatorUsername,
    Guid CorrelationId,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string? TerminalReason,
    IReadOnlyList<WorkflowStepInstanceDto> Steps,
    IReadOnlyList<WorkflowInstanceTaskDto> Tasks);

public sealed record WorkflowStepInstanceDto(
    Guid Id,
    string StepKey,
    string StepType,
    string Status,
    DateTimeOffset EnteredAt,
    DateTimeOffset? ExitedAt,
    string? Notes);

public sealed record WorkflowInstanceTaskDto(
    Guid Id,
    string StepKey,
    string TaskType,
    string Title,
    string Status,
    string Priority,
    string AssigneeUsername,
    DateTimeOffset? DueAt,
    DateTimeOffset? CompletedAt,
    string? Decision,
    string? CompletionComment);

public sealed record WorkflowTimelineEntryDto(
    string EventType,
    string? StepKey,
    Guid? TaskId,
    string? ActorUsername,
    string? Details,
    DateTimeOffset OccurredAt);
