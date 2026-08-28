using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Customers.DTOs;

namespace GreenLand.Application.Features.Billing.Customers.Queries.ListCustomers;

public sealed record ListCustomersQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<CustomerDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:customers:read";
}
