namespace GreenLand.Application.Features.Hr.PublicHolidays.DTOs;

public sealed record PublicHolidayDto(
    Guid Id,
    Guid? FacilityId,
    string? FacilityName,
    DateOnly HolidayDate,
    string Name,
    string Type,
    bool IsActive);
