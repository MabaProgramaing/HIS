namespace GreenLand.Application.Features.Hr.CallBack.DTOs;

public sealed record CallBackEventDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    DateTimeOffset CallTime,
    Guid CalledByEmployeeId,
    string CalledByEmployeeName,
    string Reason,
    DateTimeOffset? ArrivalAt,
    DateTimeOffset? DepartureAt,
    decimal? WorkedHours,
    decimal? Compensation,
    string Status);
