using FluentValidation;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetTrainingReport;

public sealed class GetTrainingReportQueryValidator : AbstractValidator<GetTrainingReportQuery>
{
    public GetTrainingReportQueryValidator()
    {
        RuleFor(x => x.ReportType).IsInEnum();

        RuleFor(x => x.EmployeeId)
            .NotEmpty()
            .When(x => x.ReportType == TrainingReportType.EmployeeTrainingHistory)
            .WithMessage("An employee is required for the Employee Training History report.");

        RuleFor(x => x.DaysAhead).GreaterThan(0);

        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart)
            .When(x => x.PeriodStart is not null && x.PeriodEnd is not null)
            .WithMessage("Period end cannot be before the period start.");

        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500);
    }
}
