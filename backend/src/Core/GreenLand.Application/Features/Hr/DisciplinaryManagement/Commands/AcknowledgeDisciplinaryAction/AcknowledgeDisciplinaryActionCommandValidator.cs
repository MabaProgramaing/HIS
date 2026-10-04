using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AcknowledgeDisciplinaryAction;

public sealed class AcknowledgeDisciplinaryActionCommandValidator : AbstractValidator<AcknowledgeDisciplinaryActionCommand>
{
    public AcknowledgeDisciplinaryActionCommandValidator()
    {
        // The AcknowledgedBy rule that used to sit here asked only that the signatory's name be non-empty
        // and short, which was the entire check on who had signed a disciplinary action. Neither identity
        // is an input now: one is derived from the case, the other from the authenticated caller.
        RuleFor(x => x.ActionId).NotEmpty();
    }
}
