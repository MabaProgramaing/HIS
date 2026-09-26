using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.ListSalesTargets;

public sealed record ListSalesTargetsQuery(Guid SalespersonId) : IQuery<Result<IReadOnlyList<SalesTargetDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:read";
}
