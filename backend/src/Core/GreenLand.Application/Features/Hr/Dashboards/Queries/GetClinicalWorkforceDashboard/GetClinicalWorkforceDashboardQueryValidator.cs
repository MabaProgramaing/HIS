using FluentValidation;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetClinicalWorkforceDashboard;

public sealed class GetClinicalWorkforceDashboardQueryValidator : AbstractValidator<GetClinicalWorkforceDashboardQuery>
{
    public GetClinicalWorkforceDashboardQueryValidator()
    {
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart)
            .WithMessage("Period end cannot be before the period start.");
    }
}
