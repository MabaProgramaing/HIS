using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;

namespace GreenLand.Application.Features.Hr.Training.Courses.Queries.GetCourseById;

public sealed record GetCourseByIdQuery(Guid Id) : IQuery<Result<TrainingCourseDto>>, IRequirePermission
{
    public string PermissionCode => "hr:training:read";
}
