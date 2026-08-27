using FluentValidation;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetEmployeeReport;

public sealed class GetEmployeeReportQueryValidator : AbstractValidator<GetEmployeeReportQuery>
{
    public GetEmployeeReportQueryValidator()
    {
        RuleFor(x => x.ReportType).IsInEnum();
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500);
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart)
            .When(x => x.PeriodStart is not null && x.PeriodEnd is not null)
            .WithMessage("Period end cannot be before the period start.");
    }
}
