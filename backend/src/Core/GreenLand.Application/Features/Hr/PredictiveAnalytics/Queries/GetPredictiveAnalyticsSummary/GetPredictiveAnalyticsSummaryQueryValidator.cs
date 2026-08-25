using FluentValidation;

namespace GreenLand.Application.Features.Hr.PredictiveAnalytics.Queries.GetPredictiveAnalyticsSummary;

public sealed class GetPredictiveAnalyticsSummaryQueryValidator : AbstractValidator<GetPredictiveAnalyticsSummaryQuery>
{
    public GetPredictiveAnalyticsSummaryQueryValidator()
    {
        RuleFor(x => x.TurnoverRiskTopN).InclusiveBetween(1, 200);
        RuleFor(x => x.CredentialRenewalDaysAhead).GreaterThan(0);
        RuleFor(x => x.PayrollAnomalyThresholdPercent).GreaterThan(0);
        RuleFor(x => x.PayrollAnomalyTrailingRunCount).InclusiveBetween(2, 36);
    }
}
