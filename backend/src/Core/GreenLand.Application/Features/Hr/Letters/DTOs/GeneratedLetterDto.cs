namespace GreenLand.Application.Features.Hr.Letters.DTOs;

public sealed record GeneratedLetterDto(
    Guid Id,
    string LetterNumber,
    Guid TemplateId,
    string TemplateName,
    string LetterType,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string RenderedContent,
    string GeneratedBy,
    string? SignedBy,
    DateTimeOffset? SignedAt,
    DateTimeOffset CreatedAt);
