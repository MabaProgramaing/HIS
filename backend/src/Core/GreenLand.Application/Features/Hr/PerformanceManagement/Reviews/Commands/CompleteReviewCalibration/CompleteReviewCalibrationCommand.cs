using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.CompleteReviewCalibration;

/// <summary>Closes out the calibration gate (spec §19.1) for one review -- callable whether or not a
/// <c>CalibrationAdjustment</c> was ever recorded against it, since a calibrator reviewing a score and
/// deciding it needs no change is still a completed calibration.</summary>
public sealed record CompleteReviewCalibrationCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:calibration:write";
}
