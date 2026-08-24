using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Calibration.Commands.RecordCalibrationAdjustment;

/// <summary>Never overwrites <see cref="PerformanceReview.OverallScore"/> -- snapshots it as
/// <see cref="CalibrationAdjustment.OriginalScore"/> alongside the calibrator's
/// <see cref="CalibrationAdjustment.AdjustedScore"/>, so both remain visible (spec §68).</summary>
public sealed class RecordCalibrationAdjustmentCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordCalibrationAdjustmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordCalibrationAdjustmentCommand request, CancellationToken cancellationToken)
    {
        var session = await unitOfWork.Repository<CalibrationSession>().GetByIdAsync(request.SessionId, cancellationToken);

        if (session is null)
            return Result.Failure<Guid>(Error.NotFound("CalibrationSession.NotFound", $"Calibration session '{request.SessionId}' was not found."));

        if (session.Status != CalibrationSessionStatus.Open)
            return Result.Failure<Guid>(Error.Conflict("CalibrationSession.NotOpen", "Only an open calibration session can record adjustments."));

        var review = await unitOfWork.Repository<PerformanceReview>().GetByIdAsync(request.PerformanceReviewId, cancellationToken);

        if (review is null)
            return Result.Failure<Guid>(Error.NotFound("PerformanceReview.NotFound", $"Performance review '{request.PerformanceReviewId}' was not found."));

        if (review.OverallScore is null)
            return Result.Failure<Guid>(Error.Conflict("PerformanceReview.NotSubmitted", "This review has not been submitted yet."));

        var adjustment = CalibrationAdjustment.Create(
            request.SessionId, request.PerformanceReviewId, review.OverallScore.Value, request.AdjustedScore,
            request.Reason, request.AdjustedById, dateTimeProvider.UtcNow);

        await unitOfWork.Repository<CalibrationAdjustment>().AddAsync(adjustment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(adjustment.Id);
    }
}
