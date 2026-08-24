using FluentValidation;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.AddCandidateEmploymentHistory;

public sealed class AddCandidateEmploymentHistoryCommandValidator : AbstractValidator<AddCandidateEmploymentHistoryCommand>
{
    public AddCandidateEmploymentHistoryCommandValidator()
    {
        RuleFor(x => x.CandidateId).NotEmpty();
        RuleFor(x => x.EmployerName).NotEmpty().MaximumLength(300);
        RuleFor(x => x.JobTitle).NotEmpty().MaximumLength(200);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null);
    }
}
