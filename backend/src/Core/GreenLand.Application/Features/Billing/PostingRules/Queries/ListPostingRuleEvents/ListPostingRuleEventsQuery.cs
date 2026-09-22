using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PostingRules.DTOs;

namespace GreenLand.Application.Features.Billing.PostingRules.Queries.ListPostingRuleEvents;

/// <summary>The fixed catalog of events a posting rule may be configured for -- lets the admin UI
/// offer a picker instead of free text, the same reasoning <c>ListWebhookEventTypesQuery</c> already
/// follows for its own fixed catalog.</summary>
public sealed record ListPostingRuleEventsQuery : IQuery<Result<IReadOnlyList<PostingRuleEventDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:posting-rules:read";
}
