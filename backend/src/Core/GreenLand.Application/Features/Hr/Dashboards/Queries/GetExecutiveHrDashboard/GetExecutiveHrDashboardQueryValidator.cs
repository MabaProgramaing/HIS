using FluentValidation;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetExecutiveHrDashboard;

public sealed class GetExecutiveHrDashboardQueryValidator : AbstractValidator<GetExecutiveHrDashboardQuery>
{
    public GetExecutiveHrDashboardQueryValidator()
    {
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart)
            .WithMessage("Period end cannot be before the period start.");
    }
}
