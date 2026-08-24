using FluentValidation;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallActivation;

public sealed class CreateOnCallActivationCommandValidator : AbstractValidator<CreateOnCallActivationCommand>
{
    public CreateOnCallActivationCommandValidator()
    {
        RuleFor(x => x.OnCallAssignmentId).NotEmpty();
    }
}
