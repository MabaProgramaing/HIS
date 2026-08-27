using FluentValidation;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetPayrollDashboard;

public sealed class GetPayrollDashboardQueryValidator : AbstractValidator<GetPayrollDashboardQuery>
{
    public GetPayrollDashboardQueryValidator()
    {
        RuleFor(x => x.PayrollRunId).NotEmpty();
        RuleFor(x => x.TrendRunCount).InclusiveBetween(1, 36);
    }
}
