namespace GreenLand.Application.Features.Hr.WorkCalendars.DTOs;

public sealed record WorkCalendarDto(
    Guid Id,
    Guid? FacilityId,
    string? FacilityName,
    string WeekendDay1,
    string? WeekendDay2,
    DateOnly EffectiveFrom,
    bool IsActive,
    DateTimeOffset CreatedAt);
