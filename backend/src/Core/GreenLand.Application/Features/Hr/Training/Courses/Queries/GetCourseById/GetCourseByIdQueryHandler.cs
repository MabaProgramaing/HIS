using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Training.Courses.Queries.GetCourseById;

public sealed class GetCourseByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCourseByIdQuery, Result<TrainingCourseDto>>
{
    public async Task<Result<TrainingCourseDto>> Handle(GetCourseByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.TrainingCourses.AsNoTracking()
            .Where(c => c.Id == request.Id)
            .Select(c => new TrainingCourseDto(
                c.Id, c.Code, c.Name, c.Category.ToString(), c.Description, c.DurationHours, c.IsMandatory,
                c.ValidityMonths, c.PositionId, c.JobId, c.OrgUnitId, c.FacilityId, c.IsActive, c.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<TrainingCourseDto>(Error.NotFound("TrainingCourse.NotFound", $"Training course '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
