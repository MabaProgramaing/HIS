namespace GreenLand.Application.Features.Hr.Facilities.DTOs;

public sealed record FacilityDto(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    string Code,
    string Name,
    string? ArabicName,
    string Type,
    string? Country,
    string? City,
    string? Address,
    string? TimeZone,
    bool IsActive,
    DateTimeOffset CreatedAt);
