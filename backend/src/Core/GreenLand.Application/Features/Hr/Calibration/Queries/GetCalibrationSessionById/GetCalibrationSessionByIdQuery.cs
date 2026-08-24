using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Calibration.DTOs;

namespace GreenLand.Application.Features.Hr.Calibration.Queries.GetCalibrationSessionById;

public sealed record GetCalibrationSessionByIdQuery(Guid Id) : IQuery<Result<CalibrationSessionDto>>, IRequirePermission
{
    public string PermissionCode => "hr:calibration:read";
}
