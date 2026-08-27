using FluentValidation;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetCredentialingReport;

public sealed class GetCredentialingReportQueryValidator : AbstractValidator<GetCredentialingReportQuery>
{
    public GetCredentialingReportQueryValidator()
    {
        RuleFor(x => x.ReportType).IsInEnum();
        RuleFor(x => x.DaysAhead).GreaterThan(0);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500);
    }
}
