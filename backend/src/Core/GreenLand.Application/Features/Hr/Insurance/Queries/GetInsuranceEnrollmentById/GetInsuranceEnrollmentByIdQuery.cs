using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Insurance.DTOs;

namespace GreenLand.Application.Features.Hr.Insurance.Queries.GetInsuranceEnrollmentById;

public sealed record GetInsuranceEnrollmentByIdQuery(Guid Id) : IQuery<Result<InsuranceEnrollmentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:read";
}
