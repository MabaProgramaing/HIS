using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.ListSalespeople;

public sealed record ListSalespeopleQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<SalespersonDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:read";
}
