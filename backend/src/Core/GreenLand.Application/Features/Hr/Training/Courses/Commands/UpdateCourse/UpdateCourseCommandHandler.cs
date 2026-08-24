using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Training.Courses.Commands.UpdateCourse;

public sealed class UpdateCourseCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateCourseCommand, Result>
{
    public async Task<Result> Handle(UpdateCourseCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<TrainingCourse>();
        var course = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (course is null)
            return Result.Failure(Error.NotFound("TrainingCourse.NotFound", $"Training course '{request.Id}' was not found."));

        if (request.PositionId is not null && await unitOfWork.Repository<Position>().GetByIdAsync(request.PositionId.Value, cancellationToken) is null)
            return Result.Failure(Error.NotFound("Position.NotFound", $"Position '{request.PositionId}' was not found."));

        if (request.JobId is not null && await unitOfWork.Repository<Job>().GetByIdAsync(request.JobId.Value, cancellationToken) is null)
            return Result.Failure(Error.NotFound("Job.NotFound", $"Job '{request.JobId}' was not found."));

        if (request.OrgUnitId is not null && await unitOfWork.Repository<OrgUnit>().GetByIdAsync(request.OrgUnitId.Value, cancellationToken) is null)
            return Result.Failure(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.OrgUnitId}' was not found."));

        if (request.FacilityId is not null && await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is null)
            return Result.Failure(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        course.Update(
            request.Name, request.Category, request.Description, request.DurationHours, request.IsMandatory,
            request.ValidityMonths, request.PositionId, request.JobId, request.OrgUnitId, request.FacilityId);

        repository.Update(course);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
