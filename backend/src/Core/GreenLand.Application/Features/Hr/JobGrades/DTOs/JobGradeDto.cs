namespace GreenLand.Application.Features.Hr.JobGrades.DTOs;

public sealed record JobGradeDto(Guid Id, string Code, string Name, string? ArabicName, int Level, bool IsActive);
