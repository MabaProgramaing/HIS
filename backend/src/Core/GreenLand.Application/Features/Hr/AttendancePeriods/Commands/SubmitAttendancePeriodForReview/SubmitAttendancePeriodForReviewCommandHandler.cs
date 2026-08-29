using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Commands.SubmitAttendancePeriodForReview;

public sealed class SubmitAttendancePeriodForReviewCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SubmitAttendancePeriodForReviewCommand, Result>
{
    public async Task<Result> Handle(SubmitAttendancePeriodForReviewCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AttendancePeriod>();
        var period = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (period is null)
            return Result.Failure(Error.NotFound("AttendancePeriod.NotFound", $"Attendance period '{request.Id}' was not found."));

        if (period.Status != AttendancePeriodStatus.Open)
            return Result.Failure(Error.Conflict("AttendancePeriod.CannotSubmitForReview", "Only an open attendance period can be submitted for review."));

        period.SubmitForReview(dateTimeProvider.UtcNow);
        repository.Update(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
