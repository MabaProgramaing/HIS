using FluentValidation;

namespace GreenLand.Application.Features.Hr.BusinessRules.Commands.UpdateBusinessRuleDefinition;

public sealed class UpdateBusinessRuleDefinitionCommandValidator : AbstractValidator<UpdateBusinessRuleDefinitionCommand>
{
    public UpdateBusinessRuleDefinitionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(150);

        // The same two checks as the create path, from the same shared rules (HIS-163). An update that
        // accepted what a create refused would leave the identical silent hole open one command along.
        this.AddConditionJsonRules(
            x => x.ConditionJson, nameof(UpdateBusinessRuleDefinitionCommand.ConditionJson));
        this.AddActionsJsonRules(
            x => x.ActionsJson, nameof(UpdateBusinessRuleDefinitionCommand.ActionsJson));

        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom).When(x => x.EffectiveTo is not null);
    }
}
