using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax.DTOs;

namespace GreenLand.Application.Features.Billing.Tax.Queries.ListTaxGroups;

public sealed record ListTaxGroupsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<TaxGroupDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:tax-codes:read";
}
