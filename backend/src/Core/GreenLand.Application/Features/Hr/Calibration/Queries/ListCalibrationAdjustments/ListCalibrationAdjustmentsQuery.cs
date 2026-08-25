using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Calibration.DTOs;

namespace GreenLand.Application.Features.Hr.Calibration.Queries.ListCalibrationAdjustments;

public sealed record ListCalibrationAdjustmentsQuery(Guid? SessionId, Guid? PerformanceReviewId)
    : IQuery<Result<List<CalibrationAdjustmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:calibration:read";
}
