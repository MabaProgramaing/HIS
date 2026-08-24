using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Calibration.Commands.CreateCalibrationSession;

public sealed record CreateCalibrationSessionCommand(
    Guid CycleId, string Name, Guid CalibratorId, Guid? OrgUnitId, Guid? FacilityId)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:calibration:write";
}
