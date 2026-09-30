using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PostingRules.Commands.CreatePostingRule;

/// <summary>Configures the GL accounts a business event posts to (spec §83), so a command handler can
/// resolve them instead of requiring the caller to specify every account every time. At least one of
/// the three accounts must be given.</summary>
public sealed record CreatePostingRuleCommand(string Event, Guid? DebitAccountId, Guid? CreditAccountId, Guid? TaxAccountId)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:posting-rules:write";
}
