using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PostingRules.DTOs;

namespace GreenLand.Application.Features.Billing.PostingRules.Queries.ListPostingRules;

public sealed record ListPostingRulesQuery : IQuery<Result<IReadOnlyList<PostingRuleDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:posting-rules:read";
}
