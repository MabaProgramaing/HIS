using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Calibration.Commands.CloseCalibrationSession;

public sealed record CloseCalibrationSessionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:calibration:write";
}
