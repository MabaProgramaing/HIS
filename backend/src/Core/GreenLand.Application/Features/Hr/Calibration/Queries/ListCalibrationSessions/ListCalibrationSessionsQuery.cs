using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Calibration.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Calibration.Queries.ListCalibrationSessions;

public sealed record ListCalibrationSessionsQuery(Guid? CycleId, CalibrationSessionStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<CalibrationSessionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:calibration:read";
}
