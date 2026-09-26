using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Training.Courses.Queries.ListCourses;

public sealed class ListCoursesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCoursesQuery, Result<PagedResult<TrainingCourseDto>>>
{
    public async Task<Result<PagedResult<TrainingCourseDto>>> Handle(ListCoursesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.TrainingCourses.AsNoTracking();

        if (request.Category is not null)
            query = query.Where(c => c.Category == request.Category);

        if (request.IsMandatory is not null)
            query = query.Where(c => c.IsMandatory == request.IsMandatory);

        if (request.IsActive is not null)
            query = query.Where(c => c.IsActive == request.IsActive);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(c => new TrainingCourseDto(
                c.Id, c.Code, c.Name, c.Category.ToString(), c.Description, c.DurationHours, c.IsMandatory,
                c.ValidityMonths, c.PositionId, c.JobId, c.OrgUnitId, c.FacilityId, c.IsActive, c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<TrainingCourseDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
