namespace GreenLand.Application.Features.Workflow.Definitions.DTOs;

public sealed record WorkflowDefinitionDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string SourceModule,
    string EntityType,
    bool IsArchived,
    IReadOnlyList<WorkflowDefinitionVersionDto> Versions);

public sealed record WorkflowDefinitionVersionDto(
    Guid Id,
    int VersionNumber,
    string Status,
    string StepsJson,
    string? ChangeReason,
    DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt);
