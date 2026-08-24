using FluentValidation;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.CreateCandidate;

public sealed class CreateCandidateCommandValidator : AbstractValidator<CreateCandidateCommand>
{
    public CreateCandidateCommandValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Gender).IsInEnum().When(x => x.Gender is not null);
        RuleFor(x => x.CurrentSalary).GreaterThanOrEqualTo(0).When(x => x.CurrentSalary is not null);
        RuleFor(x => x.ExpectedSalary).GreaterThanOrEqualTo(0).When(x => x.ExpectedSalary is not null);
        RuleFor(x => x.NoticePeriodDays).GreaterThanOrEqualTo(0).When(x => x.NoticePeriodDays is not null);
        RuleFor(x => x.RecruitmentSource).IsInEnum();
        RuleFor(x => x.ReferredByEmployeeId).NotEmpty().When(x => x.RecruitmentSource == Domain.Entities.Hr.RecruitmentSource.Referral);
    }
}
