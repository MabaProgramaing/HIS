using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.CloseDisciplinaryCase;

public sealed class CloseDisciplinaryCaseCommandValidator : AbstractValidator<CloseDisciplinaryCaseCommand>
{
    public CloseDisciplinaryCaseCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.ClosureNotes).MaximumLength(2000);
    }
}
