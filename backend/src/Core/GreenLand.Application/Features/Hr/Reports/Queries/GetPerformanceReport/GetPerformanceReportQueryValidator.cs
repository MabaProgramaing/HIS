using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetPerformanceReport;

public sealed class GetPerformanceReportQueryValidator : AbstractValidator<GetPerformanceReportQuery>
{
    public GetPerformanceReportQueryValidator()
    {
        RuleFor(x => x.ReportType).IsInEnum();

        RuleFor(x => x.CycleId)
            .NotEmpty()
            .When(x => x.ReportType != PerformanceReportType.Pip)
            .WithMessage("A review cycle is required for this report type.");

        RuleFor(x => x.HighPerformerThreshold).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.LowPerformerThreshold).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500);
    }
}
