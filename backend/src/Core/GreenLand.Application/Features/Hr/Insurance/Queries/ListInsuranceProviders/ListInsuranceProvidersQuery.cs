using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Insurance.DTOs;

namespace GreenLand.Application.Features.Hr.Insurance.Queries.ListInsuranceProviders;

public sealed record ListInsuranceProvidersQuery(bool? IsActive) : IQuery<Result<List<InsuranceProviderDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:read";
}
