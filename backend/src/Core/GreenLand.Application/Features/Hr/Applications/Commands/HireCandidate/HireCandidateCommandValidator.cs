using FluentValidation;

namespace GreenLand.Application.Features.Hr.Applications.Commands.HireCandidate;

public sealed class HireCandidateCommandValidator : AbstractValidator<HireCandidateCommand>
{
    public HireCandidateCommandValidator()
    {
        RuleFor(x => x.ApplicationId).NotEmpty();
        RuleFor(x => x.EmployeeNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.EmployeeType).IsInEnum();
        RuleFor(x => x.Fte).GreaterThan(0).LessThanOrEqualTo(1);
    }
}
