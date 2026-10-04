using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ApproveDisciplinaryActionByHr;

public sealed class ApproveDisciplinaryActionByHrCommandValidator : AbstractValidator<ApproveDisciplinaryActionByHrCommand>
{
    public ApproveDisciplinaryActionByHrCommandValidator()
    {
        // The ApprovedBy rule that used to sit here was the entire gate on who the approver was, and all it
        // asked was that the name be non-empty and short. There is nothing to validate now: the approver is
        // not an input.
        RuleFor(x => x.ActionId).NotEmpty();
    }
}
