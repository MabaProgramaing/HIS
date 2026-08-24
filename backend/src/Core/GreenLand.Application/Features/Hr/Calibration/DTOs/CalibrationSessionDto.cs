namespace GreenLand.Application.Features.Hr.Calibration.DTOs;

public sealed record CalibrationSessionDto(
    Guid Id,
    Guid CycleId,
    string CycleName,
    string Name,
    Guid? OrgUnitId,
    Guid? FacilityId,
    Guid CalibratorId,
    string CalibratorName,
    string Status,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt);
