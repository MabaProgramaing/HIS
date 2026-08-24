using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Training.Courses.Queries.ListCourses;

public sealed record ListCoursesQuery(TrainingCategory? Category, bool? IsMandatory, bool? IsActive, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<TrainingCourseDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:training:read";
}
