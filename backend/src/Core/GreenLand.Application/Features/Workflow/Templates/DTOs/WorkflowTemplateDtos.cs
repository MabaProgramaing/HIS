namespace GreenLand.Application.Features.Workflow.Templates.DTOs;

public sealed record WorkflowTemplateSummaryDto(
    Guid Id,
    string Code,
    string Channel,
    string Locale,
    string? Description,
    int LatestVersionNumber,
    string LatestVersionStatus,
    int? PublishedVersionNumber);

public sealed record WorkflowTemplateDetailDto(
    Guid Id,
    string Code,
    string Channel,
    string Locale,
    string? Description,
    IReadOnlyList<WorkflowTemplateVersionDto> Versions);

public sealed record WorkflowTemplateVersionDto(
    Guid Id,
    int VersionNumber,
    string Status,
    string Subject,
    string Body,
    string AllowedVariablesCsv,
    DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt);
