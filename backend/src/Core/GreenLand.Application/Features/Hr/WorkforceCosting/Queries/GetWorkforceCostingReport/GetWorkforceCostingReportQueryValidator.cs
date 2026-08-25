using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkforceCosting.Queries.GetWorkforceCostingReport;

public sealed class GetWorkforceCostingReportQueryValidator : AbstractValidator<GetWorkforceCostingReportQuery>
{
    public GetWorkforceCostingReportQueryValidator()
    {
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart).WithMessage("Period end cannot be before the period start.");
    }
}
