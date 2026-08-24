namespace GreenLand.Application.Features.Hr.Organizations.DTOs;

public sealed record OrganizationDto(
    Guid Id,
    string Code,
    string Name,
    string? ArabicName,
    string? LegalName,
    string? Country,
    bool IsActive,
    DateTimeOffset CreatedAt);
