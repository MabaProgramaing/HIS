using System.Linq.Expressions;
using FluentValidation;
using GreenLand.Application.Common.Services;

namespace GreenLand.Application.Features.Hr.BusinessRules;

/// <summary>
/// The condition and actions checks shared by the create and update validators (HIS-163).
///
/// <para>
/// Both commands carry the same two admin-typed JSON payloads and must refuse exactly the same things: an
/// update that accepted what a create rejected would leave the same silent hole open, one command along.
/// Neither check is written here -- <see cref="RuleConditionEvaluator.TryValidate"/> and
/// <see cref="BusinessRuleActionsParser.TryParse"/> are the readers themselves, asked whether they could use
/// what is about to be stored, which is the only arrangement in which the writer and the reader cannot
/// disagree.
/// </para>
/// </summary>
internal static class BusinessRuleJsonRules
{
    internal static void AddConditionJsonRules<TCommand>(
        this AbstractValidator<TCommand> validator, Expression<Func<TCommand, string>> conditionJson, string propertyName)
    {
        validator.RuleFor(conditionJson).NotEmpty()
            .Custom((json, context) =>
            {
                if (string.IsNullOrWhiteSpace(json))
                    return;

                if (!RuleConditionEvaluator.TryValidate(json, out var error))
                    context.AddFailure(propertyName, error!);
            });
    }

    internal static void AddActionsJsonRules<TCommand>(
        this AbstractValidator<TCommand> validator, Expression<Func<TCommand, string>> actionsJson, string propertyName)
    {
        validator.RuleFor(actionsJson).NotEmpty()
            .Custom((json, context) =>
            {
                if (string.IsNullOrWhiteSpace(json))
                    return;

                if (!BusinessRuleActionsParser.TryParse(json, out _, out var error))
                    context.AddFailure(propertyName, error!);
            });
    }
}
