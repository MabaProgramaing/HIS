namespace GreenLand.Application.Features.Workflow.Definitions.DTOs;

public sealed record WorkflowDefinitionSummaryDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string SourceModule,
    string EntityType,
    bool IsArchived,
    int LatestVersionNumber,
    string LatestVersionStatus,
    int? PublishedVersionNumber);
