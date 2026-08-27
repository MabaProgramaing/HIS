using FluentValidation;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetTurnoverAnalytics;

public sealed class GetTurnoverAnalyticsQueryValidator : AbstractValidator<GetTurnoverAnalyticsQuery>
{
    public GetTurnoverAnalyticsQueryValidator()
    {
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart)
            .WithMessage("Period end cannot be before the period start.");
    }
}
