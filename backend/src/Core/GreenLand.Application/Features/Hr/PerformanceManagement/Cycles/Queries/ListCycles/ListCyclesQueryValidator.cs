using FluentValidation;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Queries.ListCycles;

public sealed class ListCyclesQueryValidator : AbstractValidator<ListCyclesQuery>
{
    public ListCyclesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
