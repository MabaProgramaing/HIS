using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.ListBenefitEnrollments;

public sealed record ListBenefitEnrollmentsQuery(Guid? EmployeeId, BenefitEnrollmentStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<BenefitEnrollmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:read";
}
