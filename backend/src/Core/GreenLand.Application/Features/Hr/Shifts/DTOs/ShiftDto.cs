namespace GreenLand.Application.Features.Hr.Shifts.DTOs;

public sealed record ShiftDto(
    Guid Id,
    Guid FacilityId,
    string FacilityName,
    string Code,
    string Name,
    string Type,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool CrossesMidnight,
    int BreakMinutes,
    int GracePeriodMinutes,
    decimal MinimumHours,
    decimal MaximumHours,
    TimeOnly? NightWindowStart,
    TimeOnly? NightWindowEnd,
    bool IsActive);
