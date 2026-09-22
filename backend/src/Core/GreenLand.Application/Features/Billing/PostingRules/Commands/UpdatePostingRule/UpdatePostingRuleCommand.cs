using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PostingRules.Commands.UpdatePostingRule;

public sealed record UpdatePostingRuleCommand(Guid Id, Guid? DebitAccountId, Guid? CreditAccountId, Guid? TaxAccountId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:posting-rules:write";
}
