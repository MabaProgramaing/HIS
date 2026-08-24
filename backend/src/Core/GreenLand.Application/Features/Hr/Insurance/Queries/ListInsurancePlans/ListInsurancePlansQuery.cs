using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Insurance.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Insurance.Queries.ListInsurancePlans;

public sealed record ListInsurancePlansQuery(Guid? InsuranceProviderId, InsuranceCoverageType? CoverageType, bool? IsActive)
    : IQuery<Result<List<InsurancePlanDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:read";
}
