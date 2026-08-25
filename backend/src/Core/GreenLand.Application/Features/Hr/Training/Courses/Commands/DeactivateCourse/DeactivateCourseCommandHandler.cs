using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Training.Courses.Commands.DeactivateCourse;

public sealed class DeactivateCourseCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<DeactivateCourseCommand, Result>
{
    public async Task<Result> Handle(DeactivateCourseCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<TrainingCourse>();
        var course = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (course is null)
            return Result.Failure(Error.NotFound("TrainingCourse.NotFound", $"Training course '{request.Id}' was not found."));

        course.Deactivate();

        repository.Update(course);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
