using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.ListCommissionRules;

public sealed record ListCommissionRulesQuery(Guid SalespersonId) : IQuery<Result<IReadOnlyList<CommissionRuleDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:read";
}
