using FluentValidation;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.UpdateEndOfServicePolicy;

public sealed class UpdateEndOfServicePolicyCommandValidator : AbstractValidator<UpdateEndOfServicePolicyCommand>
{
    public UpdateEndOfServicePolicyCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.DaysPerYear).GreaterThan(0);
    }
}
