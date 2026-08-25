using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Queries.GetEnrollmentById;

public sealed record GetEnrollmentByIdQuery(Guid Id) : IQuery<Result<TrainingEnrollmentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:training:read";
}
