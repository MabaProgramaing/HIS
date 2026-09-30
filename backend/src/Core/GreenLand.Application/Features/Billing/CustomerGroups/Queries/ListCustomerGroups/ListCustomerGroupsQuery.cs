using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomerGroups.Queries.ListCustomerGroups;

public sealed record CustomerGroupDto(Guid Id, string Code, string NameEn, string? NameAr, bool IsActive, int CustomerCount);

public sealed record ListCustomerGroupsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<CustomerGroupDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:customers:read";
}
