using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Calibration.Commands.RecordCalibrationAdjustment;

public sealed record RecordCalibrationAdjustmentCommand(
    Guid SessionId, Guid PerformanceReviewId, decimal AdjustedScore, string Reason, Guid AdjustedById)
    : ICommand<Result<Guid>>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:calibration:write";

    Guid IRequireCallerAsApprover.ApproverId => AdjustedById;
}
