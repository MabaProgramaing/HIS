using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.Courses.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Training.Courses.Commands.CreateCourse;

public sealed class CreateCourseCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreateCourseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCourseCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<TrainingCourse>();

        var code = request.Code.Trim().ToUpperInvariant();
        var existing = await repository.FirstOrDefaultAsync(new TrainingCourseByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("TrainingCourse.CodeTaken", $"Training course code '{code}' is already in use."));

        if (request.PositionId is not null && await unitOfWork.Repository<Position>().GetByIdAsync(request.PositionId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Position.NotFound", $"Position '{request.PositionId}' was not found."));

        if (request.JobId is not null && await unitOfWork.Repository<Job>().GetByIdAsync(request.JobId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Job.NotFound", $"Job '{request.JobId}' was not found."));

        if (request.OrgUnitId is not null && await unitOfWork.Repository<OrgUnit>().GetByIdAsync(request.OrgUnitId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.OrgUnitId}' was not found."));

        if (request.FacilityId is not null && await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        var course = TrainingCourse.Create(
            request.Code, request.Name, request.Category, request.Description, request.DurationHours,
            request.IsMandatory, request.ValidityMonths, request.PositionId, request.JobId, request.OrgUnitId, request.FacilityId);

        await repository.AddAsync(course, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(course.Id);
    }
}
