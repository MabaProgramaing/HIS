using FluentValidation;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.PostingRules.Commands.CreatePostingRule;

public sealed class CreatePostingRuleCommandValidator : AbstractValidator<CreatePostingRuleCommand>
{
    public CreatePostingRuleCommandValidator()
    {
        RuleFor(x => x.Event).NotEmpty().Must(e => PostingRuleEvents.All.Contains(e))
            .WithMessage($"Event must be one of: {string.Join(", ", PostingRuleEvents.All)}.");

        RuleFor(x => x)
            .Must(x => x.DebitAccountId is not null || x.CreditAccountId is not null || x.TaxAccountId is not null)
            .WithMessage("At least one account must be configured.");
    }
}
