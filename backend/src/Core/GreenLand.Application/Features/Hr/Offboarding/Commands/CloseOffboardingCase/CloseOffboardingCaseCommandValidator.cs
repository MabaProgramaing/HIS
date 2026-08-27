using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CloseOffboardingCase;

public sealed class CloseOffboardingCaseCommandValidator : AbstractValidator<CloseOffboardingCaseCommand>
{
    public CloseOffboardingCaseCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.RehireNotes).MaximumLength(2000);
        RuleFor(x => x.ClosureNotes).MaximumLength(2000);
    }
}
