namespace GreenLand.Application.Features.Hr.JobFamilies.DTOs;

public sealed record JobFamilyDto(Guid Id, string Code, string Name, string? ArabicName, bool IsActive);
