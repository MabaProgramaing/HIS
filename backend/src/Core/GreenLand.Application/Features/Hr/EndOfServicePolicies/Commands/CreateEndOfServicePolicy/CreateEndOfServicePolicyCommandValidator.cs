using FluentValidation;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.CreateEndOfServicePolicy;

public sealed class CreateEndOfServicePolicyCommandValidator : AbstractValidator<CreateEndOfServicePolicyCommand>
{
    public CreateEndOfServicePolicyCommandValidator()
    {
        RuleFor(x => x.DaysPerYear).GreaterThan(0);
    }
}
