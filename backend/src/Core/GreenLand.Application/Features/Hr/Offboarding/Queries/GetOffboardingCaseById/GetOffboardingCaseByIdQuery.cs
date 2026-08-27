using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.GetOffboardingCaseById;

public sealed record GetOffboardingCaseByIdQuery(Guid Id) : IQuery<Result<OffboardingCaseDto>>, IRequirePermission
{
    public string PermissionCode => "hr:offboarding:read";
}
