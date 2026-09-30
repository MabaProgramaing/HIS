using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BusinessUnits.DTOs;

namespace GreenLand.Application.Features.Billing.BusinessUnits.Queries.ListBusinessUnits;

public sealed record ListBusinessUnitsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<BusinessUnitDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:business-units:read";
}
