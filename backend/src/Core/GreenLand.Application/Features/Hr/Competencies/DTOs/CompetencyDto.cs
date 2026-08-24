namespace GreenLand.Application.Features.Hr.Competencies.DTOs;

public sealed record CompetencyDto(Guid Id, string Code, string Name, string? Description, string Type, bool IsActive);
