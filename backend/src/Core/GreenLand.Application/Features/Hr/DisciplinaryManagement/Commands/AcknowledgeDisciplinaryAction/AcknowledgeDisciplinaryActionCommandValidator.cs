using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AcknowledgeDisciplinaryAction;

public sealed class AcknowledgeDisciplinaryActionCommandValidator : AbstractValidator<AcknowledgeDisciplinaryActionCommand>
{
    public AcknowledgeDisciplinaryActionCommandValidator()
    {
        RuleFor(x => x.ActionId).NotEmpty();
        RuleFor(x => x.AcknowledgedBy).NotEmpty().MaximumLength(200);
    }
}
