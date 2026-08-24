using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Calibration.Commands.RecordCalibrationAdjustment;

public sealed class RecordCalibrationAdjustmentCommandValidator : AbstractValidator<RecordCalibrationAdjustmentCommand>
{
    public RecordCalibrationAdjustmentCommandValidator()
    {
        RuleFor(x => x.SessionId).NotEmpty();
        RuleFor(x => x.PerformanceReviewId).NotEmpty();
        RuleFor(x => x.AdjustedScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.AdjustedById).NotEmpty();
    }
}
