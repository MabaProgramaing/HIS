using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Training.Courses.Commands.ActivateCourse;

public sealed class ActivateCourseCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<ActivateCourseCommand, Result>
{
    public async Task<Result> Handle(ActivateCourseCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<TrainingCourse>();
        var course = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (course is null)
            return Result.Failure(Error.NotFound("TrainingCourse.NotFound", $"Training course '{request.Id}' was not found."));

        course.Activate();

        repository.Update(course);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
