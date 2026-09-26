using FluentValidation;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.CreateBusinessRuleDefinition;

public sealed class CreateBusinessRuleDefinitionCommandValidator : AbstractValidator<CreateBusinessRuleDefinitionCommand>
{
    public CreateBusinessRuleDefinitionCommandValidator()
    {
        RuleFor(x => x.Key).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(150);

        // Both payloads are checked by the code that will later read them, not by a second opinion about
        // them (HIS-163) -- a condition or an actions list this system cannot use must not be storable,
        // because a stored one fails silently and for ever.
        this.AddConditionJsonRules(
            x => x.ConditionJson, nameof(CreateBusinessRuleDefinitionCommand.ConditionJson));
        this.AddActionsJsonRules(
            x => x.ActionsJson, nameof(CreateBusinessRuleDefinitionCommand.ActionsJson));

        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom).When(x => x.EffectiveTo is not null);
    }
}
