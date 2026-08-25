using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Queries.ListEnrollments;

public sealed record ListEnrollmentsQuery(Guid? SessionId, Guid? EmployeeId, TrainingEnrollmentStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<TrainingEnrollmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:training:read";
}
