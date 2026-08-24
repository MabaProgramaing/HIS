using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.IssueDisciplinaryAction;

public sealed class IssueDisciplinaryActionCommandValidator : AbstractValidator<IssueDisciplinaryActionCommand>
{
    public IssueDisciplinaryActionCommandValidator()
    {
        RuleFor(x => x.ActionId).NotEmpty();
    }
}
