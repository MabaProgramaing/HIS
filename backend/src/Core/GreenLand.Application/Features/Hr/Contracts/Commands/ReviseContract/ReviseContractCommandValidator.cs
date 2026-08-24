using FluentValidation;

namespace GreenLand.Application.Features.Hr.Contracts.Commands.ReviseContract;

public sealed class ReviseContractCommandValidator : AbstractValidator<ReviseContractCommand>
{
    public ReviseContractCommandValidator()
    {
        RuleFor(x => x.ContractId).NotEmpty();
        RuleFor(x => x.NewContractNumber).NotEmpty().MaximumLength(64);
        RuleFor(x => x.RevisionType).IsInEnum();
        RuleFor(x => x.ContractType).IsInEnum();
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null);
        RuleFor(x => x.ProbationMonths).GreaterThanOrEqualTo(0).When(x => x.ProbationMonths is not null);
        RuleFor(x => x.NoticePeriodDays).GreaterThanOrEqualTo(0).When(x => x.NoticePeriodDays is not null);
        RuleFor(x => x.BaseSalary).GreaterThanOrEqualTo(0).When(x => x.BaseSalary is not null);
        RuleFor(x => x.AllowancesTotal).GreaterThanOrEqualTo(0).When(x => x.AllowancesTotal is not null);
        RuleFor(x => x.WorkHoursPerWeek).GreaterThan(0).When(x => x.WorkHoursPerWeek is not null);
        RuleFor(x => x.Clauses).MaximumLength(8000);
    }
}
