namespace GreenLand.Application.Features.Hr.OnCall.DTOs;

public sealed record OnCallActivationDto(
    Guid Id,
    Guid OnCallAssignmentId,
    DateTimeOffset CallTime,
    DateTimeOffset? ResponseTime,
    DateTimeOffset? ArrivalTime,
    int? WorkDurationMinutes,
    decimal? Allowance);
