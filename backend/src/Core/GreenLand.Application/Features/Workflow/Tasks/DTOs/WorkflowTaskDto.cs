namespace GreenLand.Application.Features.Workflow.Tasks.DTOs;

/// <summary>Unified-inbox row (spec §28): presentation-safe summary + deep link, no module payloads.</summary>
public sealed record WorkflowTaskDto(
    Guid Id,
    Guid WorkflowInstanceId,
    string DefinitionName,
    string StepKey,
    string TaskType,
    string Title,
    string Status,
    string Priority,
    string SourceModule,
    string SourceEntityType,
    string SourceEntityId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DueAt,
    DateTimeOffset? CompletedAt,
    string? Decision,
    string? CompletionComment,
    string? DeepLink);

public sealed record WorkflowTaskCommentDto(
    Guid Id,
    Guid WorkflowTaskId,
    string AuthorUsername,
    string Text,
    DateTimeOffset CreatedAt);
