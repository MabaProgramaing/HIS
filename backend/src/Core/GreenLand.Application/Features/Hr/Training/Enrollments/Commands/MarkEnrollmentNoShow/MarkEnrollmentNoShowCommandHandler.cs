using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Commands.MarkEnrollmentNoShow;

public sealed class MarkEnrollmentNoShowCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<MarkEnrollmentNoShowCommand, Result>
{
    public async Task<Result> Handle(MarkEnrollmentNoShowCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<TrainingEnrollment>();
        var enrollment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (enrollment is null)
            return Result.Failure(Error.NotFound("TrainingEnrollment.NotFound", $"Training enrollment '{request.Id}' was not found."));

        if (enrollment.Status != TrainingEnrollmentStatus.Enrolled)
            return Result.Failure(Error.Conflict("TrainingEnrollment.NotEnrolled", "Only an enrolled record can be marked no-show."));

        enrollment.MarkNoShow();

        repository.Update(enrollment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
