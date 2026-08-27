using FluentValidation;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetLeaveReport;

public sealed class GetLeaveReportQueryValidator : AbstractValidator<GetLeaveReportQuery>
{
    public GetLeaveReportQueryValidator()
    {
        RuleFor(x => x.ReportType).IsInEnum();
        RuleFor(x => x.PolicyYear).InclusiveBetween(2000, 2100);
        RuleFor(x => x.DaysAhead).GreaterThan(0);
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart)
            .When(x => x.PeriodStart is not null && x.PeriodEnd is not null)
            .WithMessage("Period end cannot be before the period start.");
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500);
    }
}
