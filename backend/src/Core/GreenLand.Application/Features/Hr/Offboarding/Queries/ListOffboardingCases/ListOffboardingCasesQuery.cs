using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.ListOffboardingCases;

public sealed record ListOffboardingCasesQuery(Guid? EmployeeId, OffboardingCaseStatus? Status, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<OffboardingCaseDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:offboarding:read";
}
