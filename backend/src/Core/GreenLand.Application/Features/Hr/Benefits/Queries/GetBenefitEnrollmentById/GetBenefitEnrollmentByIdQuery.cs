using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.GetBenefitEnrollmentById;

public sealed record GetBenefitEnrollmentByIdQuery(Guid Id) : IQuery<Result<BenefitEnrollmentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:read";
}
