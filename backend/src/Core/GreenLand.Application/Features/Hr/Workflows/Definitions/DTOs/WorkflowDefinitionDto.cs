namespace GreenLand.Application.Features.Hr.Workflows.Definitions.DTOs;

public sealed record WorkflowDefinitionDto(
    Guid Id, string Key, string Name, string? Description, string EntityType, bool IsActive, DateTimeOffset CreatedAt,
    List<WorkflowStepDefinitionDto> Steps);

public sealed record WorkflowDefinitionSummaryDto(
    Guid Id, string Key, string Name, string? Description, string EntityType, bool IsActive, int StepCount, DateTimeOffset CreatedAt);
