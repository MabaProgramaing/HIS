using FluentValidation;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.CreateBusinessRuleDefinition;

public sealed class CreateBusinessRuleDefinitionCommandValidator : AbstractValidator<CreateBusinessRuleDefinitionCommand>
{
    public CreateBusinessRuleDefinitionCommandValidator()
    {
        RuleFor(x => x.Key).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ConditionJson).NotEmpty();
        RuleFor(x => x.ActionsJson).NotEmpty();
        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom).When(x => x.EffectiveTo is not null);
    }
}
