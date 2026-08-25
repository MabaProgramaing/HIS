namespace GreenLand.Application.Features.Hr.Calibration.DTOs;

public sealed record CalibrationAdjustmentDto(
    Guid Id,
    Guid SessionId,
    Guid PerformanceReviewId,
    decimal OriginalScore,
    decimal AdjustedScore,
    string Reason,
    Guid AdjustedById,
    string AdjustedByName,
    DateTimeOffset AdjustedAt);
