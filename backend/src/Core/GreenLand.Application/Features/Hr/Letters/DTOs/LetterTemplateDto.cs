namespace GreenLand.Application.Features.Hr.Letters.DTOs;

public sealed record LetterTemplateDto(
    Guid Id,
    string Code,
    string Name,
    string LetterType,
    string BodyTemplate,
    bool IsActive,
    DateTimeOffset CreatedAt);
