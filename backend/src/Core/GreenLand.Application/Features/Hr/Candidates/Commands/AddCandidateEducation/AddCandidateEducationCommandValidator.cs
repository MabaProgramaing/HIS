using FluentValidation;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.AddCandidateEducation;

public sealed class AddCandidateEducationCommandValidator : AbstractValidator<AddCandidateEducationCommand>
{
    public AddCandidateEducationCommandValidator()
    {
        RuleFor(x => x.CandidateId).NotEmpty();
        RuleFor(x => x.Institution).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Degree).NotEmpty().MaximumLength(200);
    }
}
