using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Queries.GetWorkforcePlanningSummary;

public sealed class GetWorkforcePlanningSummaryQueryValidator : AbstractValidator<GetWorkforcePlanningSummaryQuery>
{
    public GetWorkforcePlanningSummaryQueryValidator()
    {
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart).WithMessage("Period end cannot be before the period start.");
        RuleFor(x => x.RetirementAge).InclusiveBetween(40, 100);
        RuleFor(x => x.RetirementRiskWindowYears).InclusiveBetween(0, 40);
    }
}
