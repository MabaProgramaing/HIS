using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomDimensions.DTOs;

namespace GreenLand.Application.Features.Billing.CustomDimensions.Queries.ListCustomDimensions;

public sealed record ListCustomDimensionsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<CustomDimensionDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:custom-dimensions:read";
}
