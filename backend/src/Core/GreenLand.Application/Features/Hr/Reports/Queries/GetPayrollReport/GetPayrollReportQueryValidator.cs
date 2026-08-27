using FluentValidation;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetPayrollReport;

public sealed class GetPayrollReportQueryValidator : AbstractValidator<GetPayrollReportQuery>
{
    public GetPayrollReportQueryValidator()
    {
        RuleFor(x => x.ReportType).IsInEnum();
        RuleFor(x => x.PayrollRunId).NotEmpty();
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500);
    }
}
