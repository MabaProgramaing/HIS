using FluentValidation;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetAttendanceReport;

public sealed class GetAttendanceReportQueryValidator : AbstractValidator<GetAttendanceReportQuery>
{
    public GetAttendanceReportQueryValidator()
    {
        RuleFor(x => x.ReportType).IsInEnum();
        RuleFor(x => x.PeriodEnd).GreaterThanOrEqualTo(x => x.PeriodStart).WithMessage("Period end cannot be before the period start.");
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500);
    }
}
