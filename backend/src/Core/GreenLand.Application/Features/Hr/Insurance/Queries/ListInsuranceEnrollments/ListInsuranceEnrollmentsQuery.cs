using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Insurance.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Insurance.Queries.ListInsuranceEnrollments;

public sealed record ListInsuranceEnrollmentsQuery(Guid? EmployeeId, InsuranceEnrollmentStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<InsuranceEnrollmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:read";
}
